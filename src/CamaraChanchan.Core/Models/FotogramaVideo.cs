using System;
using System.Collections.Generic;
using System.Text;

namespace CamaraChanchan.Core.Models;

public sealed class FotogramaVideo
{
    public required byte[] DatosBgr24 { get; init; }
    public required int Ancho { get; init; }
    public required int Alto { get; init; }
    public required int Stride { get; init; }
}
