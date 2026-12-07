using Unity.Netcode.Components;

/// <summary>
/// NetworkTransform driven by the owning player (their CharacterController moves them locally, with
/// no wait for the host); everyone else sees the result interpolated.
/// </summary>
public class OwnerNetworkTransform : NetworkTransform
{
    protected override bool OnIsServerAuthoritative()
    {
        return false;
    }
}
