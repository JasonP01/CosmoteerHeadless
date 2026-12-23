using System;
using Halfling.Network;

namespace CosmoteerServer;

// Player is null for the host itself and the console. Unverified sources (lobby chat has no player identity) are never admins.
internal record CommandSource(MessengerID? Player, Action<string> Reply, bool Verified = true, bool Console = false)
{
    public bool IsHost => Verified && Player is null;
    public bool IsAdmin => Verified && (Player is not { } id || AdminService.IsAdmin(id));
}
