using System.Text.RegularExpressions;
namespace HELPDESK.Infrastructure.Services;
public sealed class AlmacenamientoAdjuntos
{
    public const long MaximoAbsoluto = 20 * 1024 * 1024;
    public const long MaximoSolicitud = MaximoAbsoluto + 1024 * 1024;
    public const string SufijoEliminacion = ".eliminar";
    private static readonly Regex ClaveValida = new(@"\A[0-9a-f]{32}(\.(pdf|jpg|jpeg|png|txt|docx|xlsx))?\z", RegexOptions.CultureInvariant);
    public string Directorio { get; }
    public long MaxBytes { get; }
    public AlmacenamientoAdjuntos(string directorio, long maxBytes)
    {
        if (string.IsNullOrWhiteSpace(directorio) || maxBytes < 1 || maxBytes > MaximoAbsoluto) throw new InvalidOperationException("Configuración de adjuntos inválida (límite entre 1 y 20 MiB).");
        Directorio = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directorio));
        if (Directorio == Path.GetPathRoot(Directorio)) throw new InvalidOperationException("El directorio de adjuntos debe ser exclusivo.");
        MaxBytes = maxBytes;
    }
    public void ValidarFueraDeWebRoot(string webRoot)
    {
        var publico = Path.GetFullPath(webRoot);
        ComprobarDirectorios(publico);
        if (Dentro(publico, Directorio) || Dentro(Directorio, publico)) throw new InvalidOperationException("El almacenamiento de adjuntos no puede solaparse con wwwroot.");
    }
    private static bool Dentro(string raiz, string candidato)
    {
        var relativo = Path.GetRelativePath(raiz, candidato);
        return !Path.IsPathRooted(relativo) && relativo != ".." && !relativo.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }
    public void Preparar()
    {
        ComprobarDirectorios(Directorio); Directory.CreateDirectory(Directorio); ComprobarDirectorios(Directorio);
    }
    private static void ComprobarDirectorios(string directorio)
    {
        for (DirectoryInfo? actual = new(directorio); actual != null; actual = actual.Parent)
        {
            try
            {
                var atributos = File.GetAttributes(actual.FullName);
                if ((atributos & FileAttributes.ReparsePoint) != 0 || (atributos & FileAttributes.Directory) == 0) throw new IOException("Directorio de almacenamiento no seguro.");
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }
    }
    // Solo claves generadas por el servicio. Las rutas antiguas absolutas se admiten exclusivamente dentro de la raíz configurada.
    public string Ruta(string clave)
    {
        var nombre = Path.IsPathFullyQualified(clave) ? Path.GetFileName(clave) : clave;
        if (!ClaveValida.IsMatch(nombre)) throw new IOException("Clave de almacenamiento no válida.");
        var ruta = Path.Combine(Directorio, nombre);
        if (Path.IsPathFullyQualified(clave) && !string.Equals(clave, ruta, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) throw new IOException("Ruta de almacenamiento fuera del directorio permitido.");
        return ruta;
    }
    public static bool ExisteArchivoSeguro(string ruta)
    {
        try
        {
            var atributos = File.GetAttributes(ruta);
            if ((atributos & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0) throw new IOException("El archivo de almacenamiento no es regular.");
            return true;
        }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
    }
}
