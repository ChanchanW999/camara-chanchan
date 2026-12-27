namespace CamaraChanchan.Core.Models;

public sealed record ResultadoProcesamientoVideo(
    bool Exito,
    bool AudioConservado,
    string RutaSalida,
    string Mensaje,
    int TotalCuadrosProcesados);