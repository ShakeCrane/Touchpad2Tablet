namespace AsusTouchpad;

/// <summary>Initial choice only. An automatic session still follows the first real contact.</summary>
public static class TouchpadSelection
{
    public static int Choose(List<TouchpadDevice> devices, string? oldPath, string? oldSignature, bool automatic)
    {
        if (devices.Count == 0) return -1;
        // Profiles written before signatures existed have the path only. Requiring both made those upgrades look like
        // "the device is gone", so the program silently switched to the largest pad and saved that choice over the
        // user's - unrecoverable on a machine with two collections that both call themselves a touch pad.
        var hasSignature = !string.IsNullOrEmpty(oldSignature);
        var selectedIndex = devices.FindIndex(device =>
            string.Equals(device.Path, oldPath, StringComparison.OrdinalIgnoreCase)
            && (!hasSignature || string.Equals(device.Signature, oldSignature, StringComparison.OrdinalIgnoreCase)));

        if (hasSignature && selectedIndex < 0)
        {
            // The path matched nothing but the signature might: a device that moved to another port keeps it.
            selectedIndex = devices.FindIndex(device =>
                string.Equals(device.Signature, oldSignature, StringComparison.OrdinalIgnoreCase));
        }

        // An interface saved when only the receiver was visible is not evidence of a
        // connected pad. Reconsider it when a verified integrated pad becomes available.
        if (selectedIndex >= 0 && (!automatic || devices[selectedIndex].Connection != TouchpadConnection.Receiver))
            return selectedIndex;

        var best = 0;
        var bestScore = (-1, -1, -1d, -1);

        for (var i = 0; i < devices.Count; i++)
        {
            var device = devices[i];
            int priority = device.Connection switch
            {
                TouchpadConnection.I2C => 2, TouchpadConnection.Receiver => 0, _ => 1
            };
            var area = device.Width is { } w && device.Height is { } h ? w * h : -1d;
            var score = (priority, device.DescriptorStatus == "ok" ? 1 : 0, area, device.InputLength);

            if (score.CompareTo(bestScore) > 0)
            {
                best = i;
                bestScore = score;
            }
        }

        if (selectedIndex >= 0 && (devices[best].Connection != TouchpadConnection.I2C
            || devices[best].DescriptorStatus != "ok"))
            return selectedIndex;

        return best;
    }
}
