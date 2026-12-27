using CamaraChanchan.Core.Models;

namespace CamaraChanchan.Core.Contracts;

public interface IAlmacenPerfil
{
    string RutaArchivo { get; }

    PerfilUsuario Cargar();
    void Guardar(PerfilUsuario perfil);
}