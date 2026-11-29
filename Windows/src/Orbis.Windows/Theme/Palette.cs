using Microsoft.UI;
using Microsoft.UI.Xaml;
using Windows.UI;

namespace Orbis.Windows;

/// <summary>
/// The original Search palette (Design.swift): a white/near-black ground, neutral
/// ink, a wash for the live tab, a frame a touch off the page. Light + dark pairs.
/// </summary>
public static class Palette
{
    public static Color Ground(ElementTheme theme) => theme == ElementTheme.Dark ? C(0x1C1C1C) : C(0xFFFFFF);
    public static Color Frame(ElementTheme theme) => theme == ElementTheme.Dark ? C(0x141414) : C(0xF4F4F4);
    public static Color Ink(ElementTheme theme) => theme == ElementTheme.Dark ? C(0xEDEDED) : C(0x171717);
    public static Color Muted(ElementTheme theme) => theme == ElementTheme.Dark ? C(0x949494) : C(0x8C8C8C);
    public static Color Faint(ElementTheme theme) => theme == ElementTheme.Dark ? C(0x525252) : C(0xD4D4D4);
    public static Color Hairline(ElementTheme theme) => theme == ElementTheme.Dark ? C(0x333333) : C(0xE8E8E8);
    public static Color Wash(ElementTheme theme) => theme == ElementTheme.Dark ? C(0x2C2C2C) : C(0xEFEFEF);
    public static Color Hover(ElementTheme theme) => theme == ElementTheme.Dark ? C(0x262626) : C(0xF6F6F6);
    public static Color Safe(ElementTheme theme) => theme == ElementTheme.Dark ? C(0x4ADE80) : C(0x14803D);
    public static Color Unsafe(ElementTheme theme) => theme == ElementTheme.Dark ? C(0xFBBF24) : C(0xB55408);

    private static Color C(uint rgb) => Color.FromArgb(0xFF, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
}