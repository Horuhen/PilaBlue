using System.Collections;

namespace PilaBlue.Agent;

/// <summary>
/// A list of property keys that can be passed to Windows Runtime APIs under NativeAOT.
/// Plain arrays fail there ("Failed to create a CCW for System.String[]"); this type gets
/// its WinRT vtable from the CsWinRT source generator.
/// </summary>
[WinRT.GeneratedWinRTExposedType]
internal sealed partial class WinRTStringList(params string[] items) : IEnumerable<string>
{
    public IEnumerator<string> GetEnumerator() => ((IEnumerable<string>)items).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
