using System.Collections.Generic;
using System.Text;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Hosting and joining. One player hosts (their game is the server and they play on it) and others
/// join by the host's IP address and port (local network) or by a join code (over the internet, see OnlinePlay). Solo practice is the same thing with nobody else joining.
///
/// Lives for the whole run (DontDestroyOnLoad) together with the NetworkManager it creates.
/// The host decides everything about identity: it accepts the class each player asks for in their
/// join request, spawns them at a spawn point, and keeps the score.
/// </summary>
public class GameSession : MonoBehaviour
{
    public const string MenuScene = "MainMenu";
    /// <summary>The default map (free-for-all training range).</summary>
    public const string GameScene = "SampleScene";
    public const ushort DefaultPort = 7777;

    /// <summary>Maps the host can pick (scene names in the build list) and their menu titles.</summary>
    public static readonly string[] MapScenes = { "SampleScene", "KOTH_Test", "Sportsball" };
    public static readonly string[] MapTitles = { "TRAINING RANGE  ·  FREE-FOR-ALL", "HILLTOP TEST  ·  KING OF THE HILL",
                                                  "SPORTSBALL" };
    public const int MaxPlayers = 8;
    /// <summary>Sportsball is three against three.</summary>
    public const int SportsballPlayers = 6;

    /// <summary>Most players the map being played takes.</summary>
    public int MaxPlayersHere { get { return playingScene == "Sportsball" ? SportsballPlayers : MaxPlayers; } }

    /// <summary>True when the loaded map plays in teams (Red and Blue).</summary>
    public static bool TeamsActive { get { return KingOfTheHill.TeamsActive || Sportsball.TeamsActive; } }
    /// <summary>Only copies with the same value can play together: raise it whenever you share a build that plays differently.</summary>
    const string ProtocolVersion = "rr3";

    public static GameSession Instance { get; private set; }

    // ---------------------------------------------------------------- local choices (saved between runs)
    // Launch-argument values win for this run only (they are not saved over the player's settings)
    static int? classOverride;
    static string nameOverride;
    static ushort? portOverride;
    static int? mapOverride;

    /// <summary>Index into MapScenes of the map the host plays.</summary>
    public static int SelectedMap
    {
        get { return Mathf.Clamp(mapOverride ?? PlayerPrefs.GetInt("rr.map", 0), 0, MapScenes.Length - 1); }
        set { mapOverride = null; PlayerPrefs.SetInt("rr.map", Mathf.Clamp(value, 0, MapScenes.Length - 1)); }
    }

    public static int SelectedClass
    {
        get { return classOverride ?? PlayerPrefs.GetInt("rr.class", 0); }
        set { classOverride = null; PlayerPrefs.SetInt("rr.class", value); }
    }
    public static string PlayerName
    {
        get { return nameOverride ?? PlayerPrefs.GetString("rr.name", "Player"); }
        set { nameOverride = null; PlayerPrefs.SetString("rr.name", SanitizeName(value)); }
    }
    public static string JoinAddress
    {
        get { return PlayerPrefs.GetString("rr.address", "127.0.0.1"); }
        set { PlayerPrefs.SetString("rr.address", value != null ? value.Trim() : ""); }
    }
    public static ushort Port
    {
        get { return portOverride ?? (ushort)Mathf.Clamp(PlayerPrefs.GetInt("rr.port", DefaultPort), 1, 65535); }
        set { portOverride = null; PlayerPrefs.SetInt("rr.port", value); }
    }

    /// <summary>Whether the menu hosts and joins over the internet or on the local network.</summary>
    public static bool PlayOnline
    {
        get { return PlayerPrefs.GetInt("rr.online", 0) == 1; }
        set { PlayerPrefs.SetInt("rr.online", value ? 1 : 0); }
    }

    /// <summary>Why the last game ended (shown by the main menu), or null.</summary>
    public static string LastEndReason;
    /// <summary>Address the host listens on. Default: every network interface.</summary>
    public static string ListenAddress = "0.0.0.0";

    public NetworkManager Net { get; private set; }
    public UnityTransport Transport { get; private set; }
    public bool IsHost { get { return Net != null && Net.IsListening && Net.IsHost; } }
    public bool IsRunning { get { return Net != null && Net.IsListening; } }
    /// <summary>An online game is being opened or looked for. Leave stops it.</summary>
    public bool Preparing { get; private set; }
    public bool IsBusy { get { return IsRunning || Preparing; } }
    /// <summary>The code of the online game we are in, or null on a local network.</summary>
    public string JoinCode { get; private set; }
    /// <summary>"Connecting..." etc. for the menu, or "".</summary>
    public string Status { get; private set; }

    class PlayerRecord
    {
        public string name;
        public int classIndex;
        public int kills;
        public int deaths;
        public int team;     // 0 until the player first spawns in a team mode
    }
    readonly Dictionary<ulong, PlayerRecord> records = new Dictionary<ulong, PlayerRecord>();
    readonly RelayWatch relay = new RelayWatch();
    int attempt;                        // goes up with every start and stop: what still waits for an old one gives up
    static bool udpBlocked;             // (-rr-web, for testing: as if this network blocked UDP)
    const float RelayPatience = 7f;     // for the way to the relay to open, before trying the other one (s)
    bool leaving;
    string connectAddress = "";
    string playingScene = GameScene;

    /// <summary>Host: the scene the game is played in.</summary>
    public string PlayingScene { get { return playingScene; } }

    /// <summary>The address this client connected to (for the in-game info line).</summary>
    public string ConnectAddress { get { return connectAddress; } }

    // ---------------------------------------------------------------- setup
    public static GameSession Ensure()
    {
        if (Instance != null) return Instance;
        GameObject go = new GameObject("[GameSession]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<GameSession>();
        Instance.CreateNetworkManager();
        return Instance;
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        Status = "";
    }

    void CreateNetworkManager()
    {
        GameObject go = new GameObject("NetworkManager");
        DontDestroyOnLoad(go);
        Transport = go.AddComponent<UnityTransport>();
        UnityTransport.s_DriverConstructor = relay;
        Transport.ConnectTimeoutMS = 1000;
        Transport.MaxConnectAttempts = 10;              // give up after ~10 s
        Net = go.AddComponent<NetworkManager>();
        Net.NetworkConfig = new NetworkConfig
        {
            NetworkTransport = Transport,
            ConnectionApproval = true,
            EnableSceneManagement = true,
            ForceSamePrefabs = true,
            TickRate = 30,
        };

        ClassRoster roster = ClassRoster.Load();
        if (roster == null) Debug.LogError("[Session] Resources/ClassRoster is missing (run Raygun Rush > Set Up Prototype Classes).");
        else
            for (int i = 0; i < roster.Count; i++)
                if (roster.classes[i].prefab != null) Net.AddNetworkPrefab(roster.classes[i].prefab);

        Net.ConnectionApprovalCallback = ApproveConnection;
        Net.OnClientConnectedCallback += OnClientConnected;
        Net.OnClientDisconnectCallback += OnClientDisconnected;
        Net.OnServerStarted += OnServerStarted;
        Net.OnTransportFailure += () => { if (!leaving) Leave(JoinCode != null ? "Lost the connection to the online service." : "The network connection broke down."); };
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ---------------------------------------------------------------- start / stop
    /// <summary>Host a game. inGameSceneAlready: the game scene is already open (pressing Play in it).</summary>
    public bool StartHost(bool inGameSceneAlready = false)
    {
        if (IsBusy) return false;
        Begin(null);
        Transport.UseWebSockets = false;
        Transport.SetConnectionData("127.0.0.1", Port, ListenAddress);
        Status = "Starting host...";

        if (!Net.StartHost())
        {
            Status = "";
            LastEndReason = "Could not host on port " + Port + " (is another game already using it?)";
            Debug.LogWarning("[Session] " + LastEndReason);
            return false;
        }

        Debug.Log("[Session] Hosting on port " + Port + ". Others join at: " + string.Join(", ", LocalAddresses()));
        return OpenMap(inGameSceneAlready);
    }

    void Begin(string code)
    {
        attempt++;
        LastEndReason = null;
        leaving = false;
        records.Clear();
        JoinCode = code;
        Net.NetworkConfig.ConnectionData = BuildPayload();
    }

    bool OpenMap(bool inGameSceneAlready)
    {
        if (inGameSceneAlready)
        {
            playingScene = SceneManager.GetActiveScene().name;
            SpawnPlayerFor(Net.LocalClientId);
        }
        else
        {
            playingScene = MapScenes[SelectedMap];
            if (!Application.CanStreamedLevelBeLoaded(playingScene))
            {
                Debug.LogWarning("[Session] Map '" + playingScene + "' is not in the build list; using " + GameScene + ".");
                playingScene = GameScene;
            }
            SceneEventProgressStatus s = Net.SceneManager.LoadScene(playingScene, LoadSceneMode.Single);
            if (s != SceneEventProgressStatus.Started)
            {
                LastEndReason = "Could not load the game scene (" + s + ").";
                Leave();
                return false;
            }
        }
        Status = "";
        return true;
    }

    public bool StartClient(string address)
    {
        if (IsBusy) return false;
        Begin(null);
        if (string.IsNullOrEmpty(address)) address = "127.0.0.1";
        if (address.Equals("localhost", System.StringComparison.OrdinalIgnoreCase)) address = "127.0.0.1";
        connectAddress = address;
        Transport.UseWebSockets = false;
        Transport.SetConnectionData(address, Port);
        Status = "Connecting to " + address + ":" + Port + "...";
        if (!Net.StartClient())
        {
            Status = "";
            LastEndReason = "Could not start connecting (check the address: " + address + ").";
            return false;
        }
        return true;
    }

    // ---------------------------------------------------------------- over the internet
    /// <summary>Host a game that others join with a code (JoinCode, once it runs). See Status and LastEndReason for how it goes.</summary>
    public void StartHostOnline() { if (!IsBusy) GoOnline(null); }

    /// <summary>Join an online game by its code.</summary>
    public void StartClientOnline(string code)
    {
        if (IsBusy) return;
        code = OnlinePlay.CleanCode(code);
        if (code.Length < 6) { LastEndReason = "Type the host's join code first (6 letters and numbers)."; return; }
        GoOnline(code);
    }

    /// <summary>code: the game to join, or null to host one.</summary>
    async void GoOnline(string code)
    {
        Begin(code);
        int mine = attempt;
        Preparing = true;
        try
        {
            // UDP first, as it is faster. Some networks only let web traffic out: then as that.
            for (int way = 0; way < 2; way++)
            {
                bool web = way == 1;
                Status = web ? "Trying another way through this network..." : code == null ? "Getting a join code..." : "Looking for game " + code + "...";
                string opened = code;
                if (code == null)
                {
                    var game = await OnlinePlay.Open(MaxPlayers - 1, web);
                    if (Over(mine)) return;
                    Transport.SetRelayServerData(game.data);
                    opened = game.code;
                }
                else
                {
                    var data = await OnlinePlay.Find(code, web);
                    if (Over(mine)) return;
                    Transport.SetRelayServerData(data);
                }
                Transport.UseWebSockets = web;
                leaving = false;
                records.Clear();
                connectAddress = "game " + opened;
                Status = code == null ? "Opening the online game..." : "Connecting to game " + code + "...";
                if (!(code == null ? Net.StartHost() : Net.StartClient())) throw new System.Exception("the connection did not start.");

                bool through = false;
                for (float end = Time.realtimeSinceStartup + RelayPatience; !(through = relay.Connected && (web || !udpBlocked)) && Time.realtimeSinceStartup < end;)
                {
                    await System.Threading.Tasks.Task.Delay(50);
                    if (Over(mine)) return;
                }
                if (through)
                {
                    Preparing = false;
                    if (code != null) return;           // the host answers next: OnClientConnected or OnClientDisconnected
                    JoinCode = opened;
                    Debug.Log("[Session] Hosting online. Join code: " + opened);
                    OpenMap(false);
                    return;
                }

                Debug.Log("[Session] No way to the relay over " + (web ? "web sockets" : "UDP") + ".");
                leaving = true;                         // (not worth a message yet)
                Net.Shutdown();
                while (Net.IsListening || Net.ShutdownInProgress)
                {
                    await System.Threading.Tasks.Task.Delay(50);
                    if (Over(mine)) return;
                }
            }
            Leave(OnlinePlay.NoAnswer);
        }
        catch (System.Exception e)
        {
            if (Over(mine)) return;
            Debug.LogWarning("[Session] Online: " + e);
            Leave(OnlinePlay.Explain(e, code));
        }
    }

    /// <summary>Cancelled meanwhile, or the game was closed.</summary>
    bool Over(int mine) { return this == null || mine != attempt; }

    /// <summary>Leave the game (the host ends it for everyone) and go back to the main menu.</summary>
    public void Leave(string reason = null)
    {
        if (reason != null) LastEndReason = reason;
        attempt++;
        Preparing = false;
        JoinCode = null;
        leaving = true;
        Status = "";
        NetPlayer.ControlsBlocked = false;
        if (Net != null && Net.IsListening) Net.Shutdown();
        records.Clear();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (SceneManager.GetActiveScene().name != MenuScene && Application.CanStreamedLevelBeLoaded(MenuScene))
            SceneManager.LoadScene(MenuScene);
    }

    // ---------------------------------------------------------------- join request (payload)
    static byte[] BuildPayload()
    {
        string s = ProtocolVersion + "|" + SelectedClass + "|" + PlayerName;
        return Encoding.UTF8.GetBytes(s);
    }

    static bool ParsePayload(byte[] payload, out int classIndex, out string playerName, out string version)
    {
        classIndex = 0;
        playerName = "";
        version = "";
        if (payload == null || payload.Length == 0 || payload.Length > 256) return false;
        string s;
        try { s = Encoding.UTF8.GetString(payload); }
        catch { return false; }
        string[] parts = s.Split(new[] { '|' }, 3);
        if (parts.Length < 3) return false;
        version = parts[0];
        if (!int.TryParse(parts[1], out classIndex)) return false;
        playerName = parts[2];
        return true;
    }

    public static string SanitizeName(string n)
    {
        if (string.IsNullOrEmpty(n)) return "Player";
        StringBuilder sb = new StringBuilder();
        foreach (char c in n.Trim())
        {
            if (char.IsControl(c) || c == '<' || c == '>' || c == '|' || char.IsSurrogate(c)) continue;
            sb.Append(c);
            if (sb.Length >= 16) break;
        }
        string r = sb.ToString().Trim();
        return r.Length == 0 ? "Player" : r;
    }

    void ApproveConnection(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
    {
        response.CreatePlayerObject = false;   // spawned by us once the client is in the game scene
        response.Pending = false;

        int cls;
        string n, version;
        if (!ParsePayload(request.Payload, out cls, out n, out version))
        {
            response.Approved = false;
            response.Reason = "Bad join request.";
            return;
        }
        if (version != ProtocolVersion)
        {
            response.Approved = false;
            response.Reason = "Different game version (host " + ProtocolVersion + ", you " + version + ").";
            return;
        }
        if (request.ClientNetworkId != NetworkManager.ServerClientId && Net.ConnectedClientsIds.Count >= MaxPlayersHere)
        {
            response.Approved = false;
            response.Reason = "The game is full (" + MaxPlayersHere + " players).";
            return;
        }

        ClassRoster roster = ClassRoster.Load();
        int count = roster != null ? roster.Count : 1;
        if (cls < 0 || cls >= count) cls = 0;

        records[request.ClientNetworkId] = new PlayerRecord { name = UniqueName(SanitizeName(n)), classIndex = cls };
        response.Approved = true;
    }

    string UniqueName(string n)
    {
        string candidate = n;
        int k = 2;
        while (NameTaken(candidate)) candidate = (n.Length > 13 ? n.Substring(0, 13) : n) + " " + k++;
        return candidate;
    }

    bool NameTaken(string n)
    {
        foreach (PlayerRecord r in records.Values)
            if (string.Equals(r.name, n, System.StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    // ---------------------------------------------------------------- server events
    void OnServerStarted()
    {
        Net.SceneManager.OnLoadEventCompleted -= OnLoadEventCompleted;
        Net.SceneManager.OnSynchronizeComplete -= OnSynchronizeComplete;
        Net.SceneManager.OnLoadEventCompleted += OnLoadEventCompleted;
        Net.SceneManager.OnSynchronizeComplete += OnSynchronizeComplete;
    }

    void OnLoadEventCompleted(string sceneName, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
    {
        if (!Net.IsServer || sceneName != playingScene) return;
        foreach (ulong id in completed) SpawnPlayerFor(id);
    }

    void OnSynchronizeComplete(ulong clientId)
    {
        // A player joined a game in progress and has finished loading it
        if (!Net.IsServer || SceneManager.GetActiveScene().name != playingScene) return;
        SpawnPlayerFor(clientId);
    }

    void OnClientConnected(ulong clientId)
    {
        if (Net.IsServer)
        {
            PlayerRecord r;
            if (records.TryGetValue(clientId, out r)) Debug.Log("[Session] " + r.name + " joined (client " + clientId + ").");
        }
        else if (clientId == Net.LocalClientId)
        {
            Status = "Connected. Loading the game...";
        }
    }

    void OnClientDisconnected(ulong clientId)
    {
        if (leaving) return;
        if (Net.IsServer)
        {
            PlayerRecord r;
            if (clientId != Net.LocalClientId && records.TryGetValue(clientId, out r))
            {
                Debug.Log("[Session] " + r.name + " left.");
                records.Remove(clientId);
                if (PlayerLeft != null) PlayerLeft(r.name);
            }
            return;
        }

        // We are a client: we lost the host, could not reach it, or were refused
        string reason = Net.DisconnectReason;
        if (string.IsNullOrEmpty(reason))
            reason = !Status.StartsWith("Connecting") ? "The host ended the game."
                : JoinCode != null ? "Game " + JoinCode + " does not answer. The host may have left."
                : "Could not reach a host at " + connectAddress + ":" + Port + ".";
        Debug.Log("[Session] Disconnected: " + reason);
        Leave(reason);
    }

    /// <summary>Raised on the host when a player leaves (name).</summary>
    public static event System.Action<string> PlayerLeft;

    // ---------------------------------------------------------------- players
    void SpawnPlayerFor(ulong clientId)
    {
        if (!Net.IsServer) return;
        PlayerRecord rec;
        if (!records.TryGetValue(clientId, out rec)) return;
        NetworkClient client;
        if (!Net.ConnectedClients.TryGetValue(clientId, out client)) return;
        if (client.PlayerObject != null && client.PlayerObject.IsSpawned) return;

        ClassRoster roster = ClassRoster.Load();
        ClassRoster.Entry e = roster != null ? roster.Get(rec.classIndex) : null;
        if (e == null || e.prefab == null)
        {
            Debug.LogError("[Session] No prefab for class " + rec.classIndex + ".");
            return;
        }

        // Team modes: new players join the smaller team (and keep it through class changes)
        if (TeamsActive)
        {
            if (rec.team == 0) rec.team = SmallerTeam(clientId);
        }
        else rec.team = 0;

        Vector3 pos;
        Quaternion rot;
        SpawnPoint.Pick(out pos, out rot, rec.team, null);
        GameObject go = Instantiate(e.prefab, pos, rot);
        NetPlayer np = go.GetComponent<NetPlayer>();
        if (np != null) np.ServerInit(rec.name, rec.classIndex, rec.kills, rec.deaths, rec.team);
        go.GetComponent<NetworkObject>().SpawnAsPlayerObject(clientId, true);
        Debug.Log("[Session] Spawned " + rec.name + " as " + e.displayName +
                  (rec.team != 0 ? " on the " + TeamMember.NameOf(rec.team) + " team" : "") + ".");
    }

    /// <summary>The team with fewer players (Red on a tie). Ignores the asking player.</summary>
    int SmallerTeam(ulong except)
    {
        int red = 0, blue = 0;
        foreach (KeyValuePair<ulong, PlayerRecord> kv in records)
        {
            if (kv.Key == except || !Net.ConnectedClients.ContainsKey(kv.Key)) continue;
            if (kv.Value.team == TeamMember.Red) red++;
            else if (kv.Value.team == TeamMember.Blue) blue++;
        }
        return blue < red ? TeamMember.Blue : TeamMember.Red;
    }

    /// <summary>Host: a player's team (0 = none / unknown).</summary>
    public int TeamOf(ulong clientId)
    {
        PlayerRecord r;
        return records.TryGetValue(clientId, out r) ? r.team : 0;
    }

    /// <summary>Host: the number of players on each team (connected players only).</summary>
    public void TeamCounts(out int red, out int blue)
    {
        red = blue = 0;
        if (Net == null) return;
        foreach (KeyValuePair<ulong, PlayerRecord> kv in records)
        {
            if (!Net.ConnectedClients.ContainsKey(kv.Key)) continue;
            if (kv.Value.team == TeamMember.Red) red++;
            else if (kv.Value.team == TeamMember.Blue) blue++;
        }
    }

    /// <summary>Host: move a player to the other team (used to even the teams between rounds).</summary>
    public void ServerSetTeam(ulong clientId, int teamId)
    {
        PlayerRecord r;
        if (!Net.IsServer || !records.TryGetValue(clientId, out r)) return;
        r.team = teamId;
        NetworkClient client;
        if (Net.ConnectedClients.TryGetValue(clientId, out client) && client.PlayerObject != null)
        {
            NetPlayer np = client.PlayerObject.GetComponent<NetPlayer>();
            if (np != null) np.ServerSetTeam(teamId);
        }
    }

    /// <summary>Host: replace a player's character with another class (fresh health, at a spawn point).</summary>
    public void ServerChangeClass(ulong clientId, int classIndex)
    {
        if (!Net.IsServer) return;
        PlayerRecord rec;
        if (!records.TryGetValue(clientId, out rec)) return;
        ClassRoster roster = ClassRoster.Load();
        if (roster == null || classIndex < 0 || classIndex >= roster.Count) return;

        NetworkClient client;
        if (Net.ConnectedClients.TryGetValue(clientId, out client) && client.PlayerObject != null)
        {
            NetPlayer old = client.PlayerObject.GetComponent<NetPlayer>();
            if (old != null)
            {
                rec.kills = old.kills.Value;
                rec.deaths = old.deaths.Value;
            }
            client.PlayerObject.Despawn(true);
        }
        rec.classIndex = classIndex;
        SpawnPlayerFor(clientId);
    }

    /// <summary>Host: update the score after a death.</summary>
    public void ServerRecordDeath(NetPlayer victim, NetPlayer killer)
    {
        if (victim != null)
        {
            victim.deaths.Value++;
            PlayerRecord r;
            if (records.TryGetValue(victim.OwnerClientId, out r)) r.deaths = victim.deaths.Value;
        }
        if (killer != null && killer != victim)
        {
            killer.kills.Value++;
            PlayerRecord r;
            if (records.TryGetValue(killer.OwnerClientId, out r)) r.kills = killer.kills.Value;
        }
    }

    // ---------------------------------------------------------------- command line
    static bool commandLineDone;

    /// <summary>
    /// Optional launch arguments (handy for shortcuts and testing):
    /// -rr-name &lt;name&gt; -rr-class &lt;Farmer|Ranger|Master|Flapper&gt; -rr-port &lt;port&gt; -rr-listen &lt;address&gt;
    /// then -rr-host to host right away, or -rr-join &lt;address&gt; to join right away.
    /// With -rr-online both go over the internet and -rr-join takes the code (the host's is in its log).
    /// For testing that: -rr-profile &lt;name&gt; makes a second copy on one computer another player, -rr-web acts as if the network blocked UDP.
    /// </summary>
    public static void RunCommandLineOnce()
    {
        if (commandLineDone) return;
        commandLineDone = true;

        string[] args = System.Environment.GetCommandLineArgs();
        bool host = false, online = false;
        string join = null;
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            string next = i + 1 < args.Length ? args[i + 1] : null;
            switch (a)
            {
                case "-rr-name": if (next != null) nameOverride = SanitizeName(next); break;
                case "-rr-class":
                    if (next != null)
                    {
                        ClassRoster r = ClassRoster.Load();
                        int idx = r != null ? r.IndexOf(next) : -1;
                        if (idx >= 0) classOverride = idx;
                        else Debug.LogWarning("[Session] Unknown class '" + next + "'.");
                    }
                    break;
                case "-rr-port":
                    ushort p;
                    if (next != null && ushort.TryParse(next, out p) && p > 0) portOverride = p;
                    break;
                case "-rr-listen": if (next != null) ListenAddress = next; break;
                case "-rr-map":
                    if (next != null)
                    {
                        int m = System.Array.FindIndex(MapScenes, x => string.Equals(x, next, System.StringComparison.OrdinalIgnoreCase));
                        if (m >= 0) mapOverride = m;
                        else Debug.LogWarning("[Session] Unknown map '" + next + "' (maps: " + string.Join(", ", MapScenes) + ").");
                    }
                    break;
                case "-rr-online": online = true; break;
                case "-rr-web": udpBlocked = true; break;
                case "-rr-profile": OnlinePlay.Profile = next; break;
                case "-rr-host": host = true; break;
                case "-rr-join": join = next; break;
            }
        }

        GameSession s = Ensure();
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        NetSmokeTest.StartIfRequested();
#endif
        if (host) { if (online) s.StartHostOnline(); else s.StartHost(); }
        else if (!string.IsNullOrEmpty(join)) { if (online) s.StartClientOnline(join); else s.StartClient(join); }
    }

    // ---------------------------------------------------------------- helpers
    /// <summary>This machine's LAN IPv4 addresses (what other players type to join).</summary>
    public static List<string> LocalAddresses()
    {
        List<string> list = new List<string>();
        try
        {
            foreach (System.Net.NetworkInformation.NetworkInterface ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                foreach (System.Net.NetworkInformation.UnicastIPAddressInformation a in ni.GetIPProperties().UnicastAddresses)
                {
                    if (a.Address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) continue;
                    string s = a.Address.ToString();
                    if (s.StartsWith("169.254.") || list.Contains(s)) continue;
                    list.Add(s);
                }
            }
        }
        catch (System.Exception e) { Debug.LogWarning("[Session] Could not list network addresses: " + e.Message); }
        if (list.Count == 0) list.Add("127.0.0.1");
        return list;
    }
}
