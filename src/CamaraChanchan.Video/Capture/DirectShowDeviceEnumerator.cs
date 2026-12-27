using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using CamaraChanchan.Core.Models;

namespace CamaraChanchan.Video.Capture;

internal static class DirectShowDeviceEnumerator
{
    private static readonly Guid ClsidSystemDeviceEnum = new("62BE5D10-60EB-11D0-BD3B-00A0C911CE86");
    private static readonly Guid ClsidVideoInputDeviceCategory = new("860BB310-5D01-11D0-BD3B-00A0C911CE86");
    private static readonly Guid IidPropertyBag = new("55272A00-42CB-11CE-8135-00AA004BB851");

    public static IReadOnlyList<DispositivoCamara> ListarDispositivos()
    {
        var resultado = new List<DispositivoCamara>();
        object? comObj = null;
        IEnumMoniker? enumMoniker = null;

        try
        {
            var tipo = Type.GetTypeFromCLSID(ClsidSystemDeviceEnum);
            if (tipo is null)
                return resultado;

            comObj = Activator.CreateInstance(tipo);
            if (comObj is not ICreateDevEnum devEnum)
                return resultado;

            var categoria = ClsidVideoInputDeviceCategory;
            if (devEnum.CreateClassEnumerator(ref categoria, out enumMoniker, 0) != 0 || enumMoniker is null)
                return resultado;

            var monikers = new IMoniker[1];
            var indice = 0;

            while (enumMoniker.Next(1, monikers, IntPtr.Zero) == 0)
            {
                var moniker = monikers[0];
                object? bagObj = null;

                try
                {
                    var iid = IidPropertyBag;
                    moniker.BindToStorage(null!, null, ref iid, out bagObj);

                    var nombre = $"Cámara {indice + 1}";
                    if (bagObj is IPropertyBag propBag &&
                        propBag.Read("FriendlyName", out var valor, IntPtr.Zero) == 0 &&
                        valor is string nombreLeido &&
                        !string.IsNullOrWhiteSpace(nombreLeido))
                    {
                        nombre = nombreLeido;
                    }

                    resultado.Add(new DispositivoCamara(indice, nombre));
                    indice++;
                }
                finally
                {
                    if (bagObj is not null) Marshal.ReleaseComObject(bagObj);
                    Marshal.ReleaseComObject(moniker);
                }
            }
        }
        catch
        {
            // Si el subsistema COM falla, devolvemos lo encontrado sin tumbar la app.
        }
        finally
        {
            if (enumMoniker is not null) Marshal.ReleaseComObject(enumMoniker);
            if (comObj is not null) Marshal.ReleaseComObject(comObj);
        }

        return resultado;
    }

    [ComImport]
    [Guid("29840822-5B84-11D0-BD3B-00A0C911CE86")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ICreateDevEnum
    {
        [PreserveSig]
        int CreateClassEnumerator(
            [In] ref Guid pType,
            [Out] out IEnumMoniker? ppEnumMoniker,
            [In] int dwFlags);
    }

    [ComImport]
    [Guid("55272A00-42CB-11CE-8135-00AA004BB851")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyBag
    {
        [PreserveSig]
        int Read(
            [MarshalAs(UnmanagedType.LPWStr)] string pszPropName,
            [MarshalAs(UnmanagedType.Struct)] out object? pVar,
            IntPtr pErrorLog);

        [PreserveSig]
        int Write(
            [MarshalAs(UnmanagedType.LPWStr)] string pszPropName,
            [MarshalAs(UnmanagedType.Struct)] ref object pVar);
    }
}