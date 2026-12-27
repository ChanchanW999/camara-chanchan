using System.Runtime.InteropServices;
using System.Windows.Interop;
using CamaraChanchan.Core.Contracts;
using CamaraChanchan.Core.Enums;
using CamaraChanchan.Core.Models;

namespace CamaraChanchan.Desktop.Services;

public sealed class GestorAtajosGlobalesWindows : IGestorAtajosGlobales
{
    private const int WmHotKey = 0x0312;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModWin = 0x0008;
    private const uint ModNoRepeat = 0x4000;

    private readonly Dictionary<int, AccionAtajoGlobal> _registrados = [];
    private IntPtr _hwnd;
    private HwndSource? _hwndSource;
    private bool _disposed;

    public bool EstaInicializado => _hwnd != IntPtr.Zero;

    public event Action<AccionAtajoGlobal>? AtajoPresionado;

    public void Inicializar(IntPtr ventanaHandle)
    {
        if (_disposed || ventanaHandle == IntPtr.Zero || _hwnd == ventanaHandle)
            return;

        _hwnd = ventanaHandle;
        _hwndSource = HwndSource.FromHwnd(_hwnd);
        _hwndSource?.AddHook(ProcesarMensajeVentana);
    }

    public bool AplicarAtajos(IReadOnlyList<DefinicionAtajoGlobal> atajos, out string resumenEstado)
    {
        LiberarAtajos();

        if (!EstaInicializado)
        {
            resumenEstado = "Ventana principal aún no inicializada";
            return false;
        }

        var exitosos = 0;
        var fallidos = new List<string>();

        foreach (var item in atajos)
        {
            if (string.IsNullOrWhiteSpace(item.Combinacion))
                continue;

            if (!IntentarAnalizarCombinacion(item.Combinacion, out var modificadores, out var virtualKey))
            {
                fallidos.Add($"{item.NombreAccion} (formato inválido)");
                continue;
            }

            var id = (int)item.Accion;
            if (RegisterHotKey(_hwnd, id, modificadores | ModNoRepeat, virtualKey))
            {
                _registrados[id] = item.Accion;
                exitosos++;
            }
            else
            {
                fallidos.Add($"{item.NombreAccion} ({item.Combinacion} en uso)");
            }
        }

        if (fallidos.Count == 0)
        {
            resumenEstado = exitosos > 0
                ? $"{exitosos} atajos globales activos en Windows"
                : "Sin atajos configurados";
            return true;
        }

        resumenEstado = $"{exitosos} activos · Conflictos: {string.Join(", ", fallidos)}";
        return exitosos > 0;
    }

    public void LiberarAtajos()
    {
        if (_hwnd != IntPtr.Zero)
        {
            foreach (var id in _registrados.Keys)
            {
                UnregisterHotKey(_hwnd, id);
            }
        }

        _registrados.Clear();
    }

    private IntPtr ProcesarMensajeVentana(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotKey)
        {
            var id = wParam.ToInt32();
            if (_registrados.TryGetValue(id, out var accion))
            {
                handled = true;
                AtajoPresionado?.Invoke(accion);
            }
        }

        return IntPtr.Zero;
    }

    private static bool IntentarAnalizarCombinacion(string combinacion, out uint modificadores, out uint virtualKey)
    {
        modificadores = 0;
        virtualKey = 0;

        var tokens = combinacion.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Length == 0)
            return false;

        foreach (var tokenRaw in tokens)
        {
            var token = tokenRaw.ToUpperInvariant();
            switch (token)
            {
                case "CTRL":
                case "CONTROL":
                    modificadores |= ModControl;
                    continue;
                case "ALT":
                    modificadores |= ModAlt;
                    continue;
                case "SHIFT":
                case "MAYUS":
                    modificadores |= ModShift;
                    continue;
                case "WIN":
                case "WINDOWS":
                    modificadores |= ModWin;
                    continue;
            }

            if (virtualKey != 0)
                return false;

            if (!IntentarObtenerVirtualKey(token, out virtualKey))
                return false;
        }

        // Exigir tecla válida y al menos un modificador (salvo teclas F1..F12) para no bloquear escritura normal
        var esTeclaFuncion = virtualKey is >= 0x70 and <= 0x7B;
        return virtualKey != 0 && (modificadores != 0 || esTeclaFuncion);
    }

    private static bool IntentarObtenerVirtualKey(string token, out uint vk)
    {
        vk = 0;

        if (token.Length == 1)
        {
            var c = token[0];
            if (c is >= 'A' and <= 'Z')
            {
                vk = c;
                return true;
            }

            if (c is >= '0' and <= '9')
            {
                vk = c;
                return true;
            }
        }

        if (token.StartsWith('F') && int.TryParse(token[1..], out var numF) && numF is >= 1 and <= 12)
        {
            vk = (uint)(0x70 + (numF - 1));
            return true;
        }

        return false;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        LiberarAtajos();
        _hwndSource?.RemoveHook(ProcesarMensajeVentana);
        _hwndSource = null;
        _hwnd = IntPtr.Zero;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}