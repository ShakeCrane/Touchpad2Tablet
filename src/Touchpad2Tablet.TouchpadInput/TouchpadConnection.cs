using System.Runtime.InteropServices;
using System.Text;

namespace AsusTouchpad;

public enum TouchpadConnection { Unknown, I2C, Usb, Receiver, Bluetooth }

public static class TouchpadBus
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Key
    {
        public Guid Format;
        public uint Id;
    }

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint CM_Locate_DevNodeW(out uint node, string instance, uint flags);
    [DllImport("cfgmgr32.dll", ExactSpelling = true)]
    private static extern uint CM_Get_Parent(out uint parent, uint node, uint flags);
    [DllImport("cfgmgr32.dll", ExactSpelling = true)]
    private static extern uint CM_Get_DevNode_PropertyW(uint node, in Key key, out uint type,
        [Out] byte[] data, ref uint bytes, uint flags);

    private static string Read(uint node, Guid format, uint id)
    {
        var key = new Key { Format = format, Id = id };
        byte[] data = new byte[1024];
        uint bytes = (uint)data.Length;
        return CM_Get_DevNode_PropertyW(node, in key, out uint type, data, ref bytes, 0) == 0
            && type == 18 && bytes <= data.Length
            ? Encoding.Unicode.GetString(data, 0, (int)bytes).TrimEnd('\0') : "";
    }

    internal static TouchpadConnection Lookup(string instance)
    {
        if (CM_Locate_DevNodeW(out uint node, instance, 0) != 0 || CM_Get_Parent(out uint parent, node, 0) != 0)
            return TouchpadConnection.Unknown;
        // DEVPKEY_Device_Service and DEVPKEY_Device_BusReportedDeviceDesc. Only retain the category.
        var service = Read(parent, new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 6);
        var description = Read(parent, new Guid("540B947E-8B40-45BC-A8A2-6A0B894CBDA2"), 4);
        return Classify(service, description);
    }

    public static TouchpadConnection Classify(string service, string description) =>
        service.ToLowerInvariant() switch
        {
            "hidi2c" => TouchpadConnection.I2C,
            "hidusb" when description.Contains("receiver", StringComparison.OrdinalIgnoreCase)
                || description.Contains("接收器", StringComparison.Ordinal) => TouchpadConnection.Receiver,
            "hidusb" => TouchpadConnection.Usb,
            "hidbth" or "hidbthle" => TouchpadConnection.Bluetooth,
            _ => TouchpadConnection.Unknown
        };
}
