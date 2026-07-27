using Godot;

namespace ShiftingArena.Autoload;

public partial class InputDeviceManager : Node
{
    public enum DeviceKind
    {
        KeyboardMouse,
        Xbox,
        PlayStation,
    }

    [Signal]
    public delegate void DeviceChangedEventHandler(int deviceKind);

    public DeviceKind ActiveDevice { get; private set; } = DeviceKind.KeyboardMouse;

    public override void _Input(InputEvent inputEvent)
    {
        switch (inputEvent)
        {
            case InputEventJoypadMotion motion
                when Mathf.Abs(motion.AxisValue) >= Utilities.InputMath.StickDeadzone:
                SetDevice(ResolveJoypad(motion.Device));
                break;
            case InputEventJoypadButton button when button.Pressed:
                SetDevice(ResolveJoypad(button.Device));
                break;
            case InputEventKey key when key.Pressed && !key.Echo:
            case InputEventMouseButton { Pressed: true }:
                SetDevice(DeviceKind.KeyboardMouse);
                break;
            case InputEventMouseMotion motion when motion.Relative.LengthSquared() >= 4.0f:
                SetDevice(DeviceKind.KeyboardMouse);
                break;
        }
    }

    private DeviceKind ResolveJoypad(int device)
    {
        var name = Input.GetJoyName(device).ToLowerInvariant();
        return name.Contains("playstation") || name.Contains("dualshock") || name.Contains("dualsense")
            ? DeviceKind.PlayStation
            : DeviceKind.Xbox;
    }

    private void SetDevice(DeviceKind device)
    {
        if (device == ActiveDevice)
        {
            return;
        }

        ActiveDevice = device;
        EmitSignal(SignalName.DeviceChanged, (int)device);
    }
}
