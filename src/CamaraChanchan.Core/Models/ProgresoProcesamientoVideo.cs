namespace CamaraChanchan.Core.Models;

public sealed record ProgresoProcesamientoVideo(
    int CuadroActual,
    int TotalCuadros,
    double Porcentaje,
    double FpsProcesamiento,
    string Mensaje);