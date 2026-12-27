using System;
using System.Collections.Generic;
using System.Text;

namespace CamaraChanchan.Core.Models;

public sealed record ConfiguracionVideo(int Ancho, int Alto, int Fps, string Etiqueta)
{
    public static IReadOnlyList<ConfiguracionVideo> PresetsPredeterminados { get; } =
    [
        new(1280, 720, 30, "720p — 30 FPS"),
        new(1280, 720, 60, "720p — 60 FPS"),
        new(1920, 1080, 30, "1080p — 30 FPS"),
        new(1920, 1080, 60, "1080p — 60 FPS")
    ];

    public override string ToString() => Etiqueta;
}