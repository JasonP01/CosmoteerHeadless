using CosmoteerOptimisations;

namespace CosmoteerServer;

public static class ServerMod
{
    public static void GameLoadInitializer() => Patches.Apply("pt.cosmoteer_server", "server");
}
