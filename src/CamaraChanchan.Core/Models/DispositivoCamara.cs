using System;
using System.Collections.Generic;
using System.Text;

namespace CamaraChanchan.Core.Models;

public sealed record DispositivoCamara(int Indice, string Nombre)
{
    public override string ToString() => Nombre;
}