using AsusTouchpad;
using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Touchpad2Tablet.Core.Hid;
using Touchpad2Tablet.Core.Input;
using Touchpad2Tablet.Core.Diagnostics;
using Touchpad2Tablet.Core.Mapping;
using Touchpad2Tablet.Core.Output;
using Touchpad2Tablet.Core.Settings;
using Touchpad2Tablet.VirtualTablet;
using WpfListBox = System.Windows.Controls.ListBox;
using MediaBrush = System.Windows.Media.Brush;
using MediaBrushes = System.Windows.Media.Brushes;
using Ellipse = System.Windows.Shapes.Ellipse;
using RadioButton = System.Windows.Controls.RadioButton;
using Forms = System.Windows.Forms;

namespace Touchpad2Tablet.App;

// Turns a touchpad point into a desktop point: the piece of the window that has nothing to do with the window.
internal static class CoordinateMapper
{
    public static (double X, double Y) Map(TouchPoint point, AppSettings settings) =>
        AreaMapper.Map(point.X / 65535d, point.Y / 65535d, new AreaMapping(
            settings.AreaLeft / 100d,
            settings.AreaTop / 100d,
            settings.AreaWidth / 100d,
            settings.AreaHeight / 100d,
            settings.InvertX,
            settings.InvertY,
            settings.RotationDegrees));
}

/// <summary>
/// The last point the backend actually received, next to what produced it. A "the cursor is in the wrong
/// place" report is only actionable when raw, normalised, area-mapped and published values are all visible.
/// </summary>
/// <summary>
/// One published point with both ends of the chain. Immutable and swapped as a single reference, so a reader
/// can never see the raw value of one frame next to the mapped value of another. Units are in the names:
/// <c>U16</c> is the 0..65535 normalised range, <c>01</c> the 0..1 fraction the backends take.
/// </summary>
