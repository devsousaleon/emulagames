using System.Runtime.InteropServices;

namespace EmulaGames.Infrastructure.Consoles;

// Inputs has the name of each button in EmulaGames and its position in this model of controller, in the format of ares.
internal sealed record Controller(string Id, IReadOnlyDictionary<string, string> Inputs);

// Uses the same SDL as ares, which guarantees the same identifiers and the same order.
internal static class SdlControllers
{
    private const uint JoystickAndGamepad = 0x2200;
    private const int ButtonInput = 1, AxisInput = 2, HatInput = 3;
    private const int Full = 32767, Negative = -32768;

    // The position in each list is the number of the button or of the axis in SDL.
    private static readonly string[] Buttons =
    [
        "FaceSouth", "FaceEast", "FaceWest", "FaceNorth", "Back", "Guide", "Start", "LeftStick", "RightStick",
        "LeftShoulder", "RightShoulder", "DPadUp", "DPadDown", "DPadLeft", "DPadRight",
    ];
    private static readonly string[] Axes = ["LeftX", "LeftY", "RightX", "RightY", "LeftTrigger", "RightTrigger"];

    public static readonly HashSet<string> Names = [.. Buttons, .. Axes.Select(axis => "+" + axis), .. Axes.Take(4).Select(axis => "-" + axis)];

    [StructLayout(LayoutKind.Sequential)]
    internal struct Binding
    {
        public int InputType, Input, InputMinimum, InputMaximum, OutputType, Output, OutputMinimum, OutputMaximum;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Guid16 { public ulong First, Second; }

    // Position of the input when it reaches the value that activates the button.
    private static string? Position(Binding binding, int value) => binding.InputType switch
    {
        ButtonInput => "3/" + binding.Input,
        AxisInput when value != 0 => $"0/{binding.Input}/{(value > 0 ? "Hi" : "Lo")}",
        // Here the minimum is the direction: up, right, down and left. ares has one horizontal and one vertical axis for each hat.
        HatInput => binding.InputMinimum switch
        {
            1 => $"1/{binding.Input * 2 + 1}/Lo", 2 => $"1/{binding.Input * 2}/Hi", 4 => $"1/{binding.Input * 2 + 1}/Hi", 8 => $"1/{binding.Input * 2}/Lo", _ => null,
        },
        _ => null,
    };

    internal static IReadOnlyDictionary<string, string> Translate(IEnumerable<Binding> bindings)
    {
        var inputs = new Dictionary<string, string>();
        void Add(string name, string? position) { if (position is not null && !inputs.ContainsKey(name)) inputs[name] = position; }
        foreach (var binding in bindings)
        {
            if (binding.OutputType == ButtonInput && binding.Output >= 0 && binding.Output < Buttons.Length) Add(Buttons[binding.Output], Position(binding, binding.InputMaximum));
            if (binding.OutputType != AxisInput || binding.Output < 0 || binding.Output >= Axes.Length) continue;
            foreach (var (sign, extreme) in new[] { ("+", Full), ("-", Negative) })
            {
                if (binding.OutputMaximum != extreme && binding.OutputMinimum != extreme) continue;
                Add(sign + Axes[binding.Output], Position(binding, binding.OutputMaximum == extreme ? binding.InputMaximum : binding.InputMinimum));
            }
        }
        return inputs;
    }

    public static IReadOnlyList<Controller> Connected(string folder)
    {
        // After this, Windows finds the other functions in the library that is already loaded.
        if (LoadLibrary(Path.Combine(folder, "SDL3.dll")) == IntPtr.Zero) return [];
        try
        {
            if (!SDL_Init(JoystickAndGamepad)) return [];
            try
            {
                // Some controllers appear a moment after the start.
                for (var attempt = 0; attempt < 10; attempt++)
                {
                    SDL_UpdateJoysticks();
                    Thread.Sleep(20);
                }
                return Read();
            }
            finally { SDL_Quit(); }
        }
        // Without the controllers, the keyboard still works.
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException) { return []; }
    }

    private static List<Controller> Read()
    {
        var controllers = new List<Controller>();
        var models = new List<string>();
        var list = SDL_GetJoysticks(out var count);
        if (list == IntPtr.Zero) return controllers;
        for (var index = 0; index < count; index++)
        {
            var id = unchecked((uint)Marshal.ReadInt32(list, index * 4));
            var guid = SDL_GetJoystickGUIDForID(id);
            var model = string.Concat(BitConverter.GetBytes(guid.First).Concat(BitConverter.GetBytes(guid.Second)).Select(value => value.ToString("x2")));
            // Equal controllers are told apart by the order.
            var slot = models.Count(item => item == model);
            models.Add(model);
            if (!SDL_IsGamepad(id)) continue;
            var gamepad = SDL_OpenGamepad(id);
            if (gamepad == IntPtr.Zero) continue;
            var bindings = SDL_GetGamepadBindings(gamepad, out var total);
            if (bindings != IntPtr.Zero)
            {
                controllers.Add(new(model + "/" + slot, Translate(Enumerable.Range(0, total)
                    .Select(item => (Binding)Marshal.PtrToStructure(Marshal.ReadIntPtr(bindings, item * IntPtr.Size), typeof(Binding))))));
                SDL_free(bindings);
            }
            SDL_CloseGamepad(gamepad);
        }
        SDL_free(list);
        return controllers;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadLibrary(string file);

    [DllImport("SDL3.dll", CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.I1)]
    private static extern bool SDL_Init(uint systems);

    [DllImport("SDL3.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern void SDL_Quit();

    [DllImport("SDL3.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern void SDL_UpdateJoysticks();

    [DllImport("SDL3.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr SDL_GetJoysticks(out int count);

    [DllImport("SDL3.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern Guid16 SDL_GetJoystickGUIDForID(uint id);

    [DllImport("SDL3.dll", CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.I1)]
    private static extern bool SDL_IsGamepad(uint id);

    [DllImport("SDL3.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr SDL_OpenGamepad(uint id);

    [DllImport("SDL3.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern void SDL_CloseGamepad(IntPtr gamepad);

    [DllImport("SDL3.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr SDL_GetGamepadBindings(IntPtr gamepad, out int count);

    [DllImport("SDL3.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern void SDL_free(IntPtr memory);
}
