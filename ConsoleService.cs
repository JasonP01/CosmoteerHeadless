using System;
using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Halfling;
using Halfling.Logging;
using Microsoft.Win32.SafeHandles;

namespace CosmoteerServer;

internal static partial class ConsoleService
{
    private const int StdInput = -10, StdOutput = -11, StdError = -12;

    private static readonly ConcurrentQueue<string> Lines = new();
    private static readonly CommandSource Source = new(null, text => Logger.Log($"[server] > {text}"), Console: true);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AttachConsole(int processId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllocConsole();

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetStdHandle(int which, nint handle);

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFile(string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    public static void Start()
    {
        if (!Open())
        {
            Logger.Log("[server] no console available, console input disabled");
            return;
        }
        new Thread(Read) { IsBackground = true, Name = "server-console" }.Start();
        App.Director.FrameEnded += Drain;
        Logger.Log("[server] console input ready");
    }

    // The game runs without a console of its own, so attach to the launcher's console (or make one) and use it directly.
    private static bool Open()
    {
        if (!AttachConsole(-1) && !AllocConsole()) return false;

        var input = _inHandle = CreateFile("CONIN$", 0xC0000000, 3, 0, 3, 0, 0);
        var output = _outHandle = CreateFile("CONOUT$", 0xC0000000, 3, 0, 3, 0, 0);
        if (input.IsInvalid || output.IsInvalid) return false;

        SetStdHandle(StdInput, input.DangerousGetHandle());
        SetStdHandle(StdOutput, output.DangerousGetHandle());
        SetStdHandle(StdError, output.DangerousGetHandle());
        _in = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8);
        return true;
    }

    private static TextReader _in = TextReader.Null;
    private static SafeFileHandle? _inHandle, _outHandle;

    private static void Read()
    {
        try
        {
            while (_in.ReadLine() is { } line)
            {
                var command = line.Trim().TrimStart('!').ToLowerInvariant();
                if (command == "stop force") ShutdownService.Watchdog(45, restart: false);
                else if (command == "restartgame") ShutdownService.Watchdog(100, restart: true);
                Lines.Enqueue(line);
            }
        }
        catch (Exception e)
        {
            Logger.Log($"[server] console input failed: {e.Message}");
        }
        Logger.Log("[server] console input closed");
    }

    private static void Drain(object? sender, EventArgs e)
    {
        while (Lines.TryDequeue(out var line))
            if (line.Trim().Length > 0) CommandService.Run(Source, line);
    }
}
