namespace LiquidWindows.Ui;

record struct Ink(float R, float G, float B, float A) { public static implicit operator Vortice.Mathematics.Color4(Ink c) => new(c.R, c.G, c.B, c.A); }
