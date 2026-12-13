using System;
using System.Diagnostics;

namespace Touchpad2Tablet.Core.Diagnostics;

/// <summary>
/// Turns an exception into something safe to write to a log that players paste into public issues.
///
/// <see cref="Exception.Message"/> and the stack trace routinely contain full paths - most of this program's failures
/// are file failures, and those paths start with <c>C:\Users\&lt;name&gt;\</c>. The type, the HResult and the frame that
/// threw are what a maintainer needs; the message is kept behind <c>--trace-reports</c>.
/// </summary>
public static class LogSafeException
{
    /// <summary>Something to log for anyone, with no paths and no user names.</summary>
    public static string Describe(Exception exception)
    {
        var frame = new StackTrace(exception, fNeedFileInfo: false).GetFrame(0);
        var method = frame?.GetMethod();
        var where = method is null ? "?" : $"{method.DeclaringType?.Name}.{method.Name}";

        return $"{exception.GetType().Name} hr=0x{exception.HResult:X8} at {where}";
    }

    /// <summary>The same plus the message, for a session that explicitly asked for verbose tracing.</summary>
    public static string DescribeVerbose(Exception exception) =>
        Describe(exception) + " message=" + exception.Message.Replace('\n', ' ').Replace('\r', ' ');
}
