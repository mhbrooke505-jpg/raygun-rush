using System;
using System.Text;
using System.Threading.Tasks;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;

/// <summary>
/// Playing over the internet: both sides connect out to Unity's Relay service, which passes everything between them,
/// so nobody opens a port or types an address. The host gets a short code that the others join with.
/// Needs the project to be linked to a Unity Cloud project with Relay switched on (Edit > Project Settings > Services).
/// GameSession does the hosting and joining.
/// </summary>
public static class OnlinePlay
{
    /// <summary>A test copy on the same computer can be a player of its own (-rr-profile).</summary>
    public static string Profile;

    const float Patience = 25f;         // for the service to answer (s)

    static async Task SignIn()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized)
        {
            InitializationOptions o = new InitializationOptions();
            if (!string.IsNullOrEmpty(Profile)) o.SetProfile(Profile);
            await UnityServices.InitializeAsync(o);
        }
        // Without an account: nothing is asked of the player
        IAuthenticationService auth = AuthenticationService.Instance;
        if (!auth.IsSignedIn || auth.IsExpired) await auth.SignInAnonymouslyAsync();
    }

    /// <summary>web: as secure web traffic (TCP) instead of UDP, for networks that block that.</summary>
    static string Route(bool web) { return web ? "wss" : "dtls"; }

    /// <summary>Opens a game for this many others. Throws when the service can't be reached or refuses (see Explain).</summary>
    public static Task<(RelayServerData data, string code)> Open(int others, bool web) { return InTime(OpenNow(others, web)); }

    static async Task<(RelayServerData, string)> OpenNow(int others, bool web)
    {
        await SignIn();
        Allocation a = await RelayService.Instance.CreateAllocationAsync(others);
        string code = await RelayService.Instance.GetJoinCodeAsync(a.AllocationId);
        UnityEngine.Debug.Log("[Online] Relay in " + a.Region + " over " + Route(web) + ".");
        return (a.ToRelayServerData(Route(web)), code);
    }

    /// <summary>Finds the game with this code. Throws like Open.</summary>
    public static Task<RelayServerData> Find(string code, bool web) { return InTime(FindNow(code, web)); }

    static async Task<RelayServerData> FindNow(string code, bool web)
    {
        await SignIn();
        JoinAllocation a = await RelayService.Instance.JoinAllocationAsync(code);
        UnityEngine.Debug.Log("[Online] Relay in " + a.Region + " over " + Route(web) + ".");
        return a.ToRelayServerData(Route(web));
    }

    static async Task<T> InTime<T>(Task<T> work)
    {
        if (await Task.WhenAny(work, Task.Delay(TimeSpan.FromSeconds(Patience))) == work) return await work;
        _ = work.ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted);      // (looked at, so that it is not reported later)
        throw new TimeoutException();
    }

    /// <summary>A code as it was typed: without spaces and dashes, in capitals.</summary>
    public static string CleanCode(string typed)
    {
        StringBuilder sb = new StringBuilder();
        foreach (char c in typed ?? "") if (c < 128 && char.IsLetterOrDigit(c)) sb.Append(char.ToUpperInvariant(c));
        return sb.ToString();
    }

    /// <summary>What went wrong, for the player.</summary>
    public static string Explain(Exception e, string code)
    {
        RelayServiceException r = e as RelayServiceException;
        if (r != null)
            switch (r.Reason)
            {
                case RelayExceptionReason.JoinCodeNotFound:
                case RelayExceptionReason.AllocationNotFound:
                case RelayExceptionReason.EntityNotFound:
                case RelayExceptionReason.InvalidRequest:
                case RelayExceptionReason.InvalidArgument:
                    if (code != null) return "There is no game with the code " + code + ". Check it with the host (it changes every game).";
                    break;
                case RelayExceptionReason.RateLimited: return "Too many tries in a short time. Wait a minute and try again.";
                case RelayExceptionReason.InactiveProject:
                case RelayExceptionReason.Forbidden:
                case RelayExceptionReason.Unauthorized:
                case RelayExceptionReason.PaymentRequired: return "Online play is not switched on for this game (Relay, in the Unity Cloud dashboard). Local play still works.";
                case RelayExceptionReason.NetworkError: return NoAnswer;
            }
        RequestFailedException f = e as RequestFailedException;
        if (e is TimeoutException || (f != null && (f.ErrorCode == CommonErrorCodes.TransportError || f.ErrorCode == CommonErrorCodes.Timeout))) return NoAnswer;
        return "Online play did not work: " + e.Message;
    }

    public const string NoAnswer = "Could not reach the online service. Check the internet connection, or play on a local network.";
}

/// <summary>Makes the transport's driver as usual and keeps hold of it: the only way to see whether the connection to the relay stands.</summary>
public class RelayWatch : INetworkStreamDriverConstructor
{
    NetworkDriver driver;

    public void CreateDriver(UnityTransport transport, out NetworkDriver made, out NetworkPipeline fragmented, out NetworkPipeline sequenced, out NetworkPipeline reliable)
    {
        transport.CreateDriver(transport, out made, out fragmented, out sequenced, out reliable);
        driver = made;
    }

    public bool Connected { get { return driver.IsCreated && driver.GetRelayConnectionStatus() == RelayConnectionStatus.Established; } }
}
