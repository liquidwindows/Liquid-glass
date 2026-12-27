using System.Drawing;

namespace LiquidWindows.Core;

public static class Fullscreen {
    const long Caption = 0xC00000, ThickFrame = 0x40000;
    /// Une fenetre agrandie couvre aussi tout l'ecran quand la barre se masque seule : on la reconnait a son cadre.
    public static bool Is(Rectangle window, long style, Rectangle screen) =>
        window.Contains(screen) && (style & Caption) != Caption && (style & ThickFrame) == 0;
}
