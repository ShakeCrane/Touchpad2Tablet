namespace Touchpad2Tablet.Core.Hid;

/// <summary>A single top-level collection exposed by one HID interface.</summary>
public sealed record HidLinkCollection(
    ushort LinkCollection,
    ushort ParentLinkCollection,
    int NodeType,
    ushort UsagePage,
    ushort Usage)
{
    public bool IsTouchpad => UsagePage == 0x0D && Usage == 0x05;
    public bool IsTouchScreen => UsagePage == 0x0D && Usage == 0x04;
    public bool IsPen => UsagePage == 0x0D && Usage == 0x02;
    public bool IsVendorDefined => UsagePage == 0xFF00;
}

/// <summary>Everything a caller needs to identify one HID collection without guessing from names.</summary>
public sealed record HidDeviceInfo(
    string DevicePath,
    string DeviceGroupKey,
    ushort VendorId,
    ushort ProductId,
    ushort VersionNumber,
    string ProductName,
    string ManufacturerName,
    string SerialNumber,
    ushort UsagePage,
    ushort Usage,
    int InputReportByteLength,
    int OutputReportByteLength,
    int FeatureReportByteLength,
    IReadOnlyList<HidLinkCollection> LinkCollections)
{
    /// <summary>Usage page/usage of the collection this interface represents.</summary>
    public bool IsTouchpad => UsagePage == 0x0D && Usage == 0x05;
    public bool IsPen => UsagePage == 0x0D && Usage == 0x02;

    /// <summary>True when the descriptor contains a pen collection anywhere (not just this interface).</summary>
    public bool HasPenCollection => LinkCollections.Any(c => c.IsPen);

    public override string ToString() =>
        $"{VendorId:X4}:{ProductId:X4} {UsagePage:X2}/{Usage:X2} {ProductName} [{InputReportByteLength}/"
        + $"{OutputReportByteLength}/{FeatureReportByteLength}]";
}
