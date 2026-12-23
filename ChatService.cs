using System;
using System.Collections.Generic;
using Cosmoteer.Multiplayer;
using HarmonyLib;
using Halfling;
using Halfling.Logging;
using Halfling.Network;

namespace CosmoteerServer;

[HarmonyPatch(typeof(ChannelChatProvider), MethodType.Constructor, typeof(IChannel), typeof(TransmitMode), typeof(bool))]
internal static class ChatService
{
    private const string ServerName = "Server";

    private static readonly Queue<(IChatProvider Chat, ChatMessage Msg, MessengerID? Sender, bool Verified)> Pending = new();
    private static IChatProvider? _game, _lobby;

    // Set while a client's message is being handled.
    internal static Message? Incoming;

    private static void Postfix(ChannelChatProvider __instance, bool isServer)
    {
        if (!isServer) return;
        _game = __instance;
        // Without a sender it only counts as the host if it didn't come from the network.
        __instance.ChatReceived += msg => OnChat(__instance, msg, Incoming?.SenderID, Incoming is not { SenderID: null });
    }

    internal static void OnLobbyEnabled(IChatProvider lobby)
    {
        _lobby = lobby;
        lobby.ChatReceived += msg => OnChat(lobby, msg, null, false);
    }

    public static void Say(string text)
    {
        Reply(_game, text);
        Reply(_lobby, text);
    }

    public static void Reply(IChatProvider? chat, string text)
    {
        try
        {
            if (chat is { CanSendChat: true }) chat.SendChat(new ChatMessage(ServerName, text));
        }
        catch (Exception e)
        {
            Logger.Log($"[server] chat send failed: {e.Message}");
        }
    }

    private static void OnChat(IChatProvider chat, ChatMessage msg, MessengerID? sender, bool verified)
    {
        if (msg.PlayerName == ServerName) return;
        Logger.Log($"[server] {(verified ? "chat" : "lobby")} {msg.PlayerName} ({msg.UniquePlayerKey ?? "host"}): {msg.Text}");
        if (!msg.Text.StartsWith('!')) return;

        // Runs next frame so the command is relayed to clients before any reply.
        if (Pending.Count == 0) App.Director.FrameEnded += Drain;
        Pending.Enqueue((chat, msg, sender, verified));
    }

    private static void Drain(object? sender, EventArgs e)
    {
        App.Director.FrameEnded -= Drain;
        while (Pending.TryDequeue(out var item))
            CommandService.Run(new CommandSource(item.Sender, text => Reply(item.Chat, text), item.Verified), item.Msg.Text);
    }
}

[HarmonyPatch(typeof(ChannelChatProvider), nameof(ChannelChatProvider.OnMessageReceived))]
internal static class ChatSenderPatch
{
    private static void Prefix(MessageReceivedEventArgs e) => ChatService.Incoming = e.Message;
    private static void Finalizer() => ChatService.Incoming = null;
}

[HarmonyPatch(typeof(BroadcastLobbyProvider), nameof(BroadcastLobbyProvider.Enable))]
internal static class LobbyChatPatch
{
    // Disable() clears the chat handlers, so subscribe again on every Enable().
    private static void Postfix(BroadcastLobbyProvider __instance) => ChatService.OnLobbyEnabled(__instance);
}
