using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using HELPDESK.Application.Exceptions;
namespace HELPDESK.Infrastructure.Services;
internal static class ValidacionAdjuntos
{
    private static readonly Dictionary<string, string> Tipos = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf", [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png", [".txt"] = "text/plain",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document", [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
    };
    public static (string Nombre, string Extension, string Mime) Nombre(string nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre) || nombre.Length > 255 || nombre != nombre.Trim() || nombre.Any(c => char.IsControl(c) || c is '/' or '\\' or ':' or '<' or '>' or '"' or '|' or '?' or '*' || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format) || nombre.StartsWith('.') || nombre.EndsWith('.')) throw new OperacionIncidenciaException("El nombre del archivo no es válido.");
        var extension = Path.GetExtension(nombre).ToLowerInvariant();
        if (!Tipos.TryGetValue(extension, out var mime)) throw new OperacionIncidenciaException("Formato no permitido. Usa PDF, JPG/JPEG, PNG, TXT, DOCX o XLSX.");
        var baseNombre = nombre.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
        if (baseNombre is "CON" or "PRN" or "AUX" or "NUL" || (baseNombre.Length == 4 && (baseNombre.StartsWith("COM", StringComparison.Ordinal) || baseNombre.StartsWith("LPT", StringComparison.Ordinal)) && char.IsDigit(baseNombre[3]))) throw new OperacionIncidenciaException("El nombre del archivo no es válido.");
        return (nombre, extension, mime);
    }
    public static async Task<byte[]> LeerAsync(Stream contenido, long maximo, CancellationToken ct)
    {
        using var buffer = new MemoryStream(); var bloque = new byte[81920];
        while (true)
        {
            var leidos = await contenido.ReadAsync(bloque.AsMemory(), ct);
            if (leidos == 0) break;
            if (buffer.Length + leidos > maximo) throw new OperacionIncidenciaException("El archivo supera el tamaño máximo permitido.");
            buffer.Write(bloque, 0, leidos);
        }
        if (buffer.Length == 0) throw new OperacionIncidenciaException("No se permiten archivos vacíos.");
        return buffer.ToArray();
    }
    public static void Validar(byte[] datos, string extension)
    {
        bool valido;
        try { valido = extension switch { ".txt" => Texto(datos), ".pdf" => Pdf(datos), ".png" => Png(datos), ".jpg" or ".jpeg" => Jpeg(datos), ".docx" or ".xlsx" => Office(datos, extension), _ => false }; }
        catch (Exception ex) when (ex is IOException or InvalidDataException or XmlException or ArgumentException or NotSupportedException or OverflowException) { valido = false; }
        if (!valido) throw new OperacionIncidenciaException("El contenido no coincide con el formato permitido o está dañado.");
    }
    private static bool Texto(byte[] datos)
    {
        var texto = new UTF8Encoding(false, true).GetString(datos);
        return texto.Any(c => !char.IsWhiteSpace(c) && c != '\uFEFF') && texto.All(c => !char.IsControl(c) || c is '\r' or '\n' or '\t');
    }
    private static bool Pdf(byte[] datos)
    {
        if (datos.Length < 16 || !datos.AsSpan().StartsWith("%PDF-"u8) || datos[5] is < (byte)'1' or > (byte)'2' || datos[6] != (byte)'.' || datos[7] is < (byte)'0' or > (byte)'9') return false;
        var cola = datos.AsSpan(Math.Max(0, datos.Length - 1024)); var eof = cola.LastIndexOf("%%EOF"u8);
        if (eof < 0) return false;
        var inicio = cola[..eof].LastIndexOf("startxref"u8);
        if (inicio < 0) return false;
        var referencia = Encoding.ASCII.GetString(cola[(inicio + 9)..eof]).Trim();
        if (!int.TryParse(referencia, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var offset) || offset <= 0 || offset >= datos.Length - 8) return false;
        var xref = datos.AsSpan(offset, Math.Min(4096, datos.Length - offset));
        if (!xref.StartsWith("xref"u8) && (xref.IndexOf(" obj"u8) < 0 || xref.IndexOf("/XRef"u8) < 0)) return false;
        foreach (var b in cola[(eof+5)..]) if (b is not (0 or 9 or 10 or 12 or 13 or 32)) return false;
        return true;
    }
    private static bool Png(byte[] datos)
    {
        ReadOnlySpan<byte> firma = [137,80,78,71,13,10,26,10];
        if (!datos.AsSpan().StartsWith(firma)) return false;
        int p = 8; bool cabecera = false, imagen = false;
        while (p <= datos.Length - 12)
        {
            var longitud = BinaryPrimitives.ReadUInt32BigEndian(datos.AsSpan(p,4)); if (longitud > datos.Length - p - 12) return false;
            int n=(int)longitud; var tipo=datos.AsSpan(p+4,4); var contenido=datos.AsSpan(p+8,n);
            if (Crc(datos.AsSpan(p+4,n+4)) != BinaryPrimitives.ReadUInt32BigEndian(datos.AsSpan(p+8+n,4))) return false;
            if (!cabecera)
            {
                if (!tipo.SequenceEqual("IHDR"u8) || n != 13 || BinaryPrimitives.ReadUInt32BigEndian(contenido[..4]) == 0 || BinaryPrimitives.ReadUInt32BigEndian(contenido.Slice(4,4)) == 0) return false;
                cabecera=true;
            }
            else if (tipo.SequenceEqual("IHDR"u8)) return false;
            if (tipo.SequenceEqual("IDAT"u8) && n > 0) imagen=true;
            p+=n+12; if (tipo.SequenceEqual("IEND"u8)) return n==0 && imagen && p==datos.Length;
        }
        return false;
    }
    private static uint Crc(ReadOnlySpan<byte> bytes)
    {
        uint crc=0xffffffff; foreach(var b in bytes) { crc^=b; for(int i=0;i<8;i++) crc=(crc>>1)^((crc&1)==0?0u:0xedb88320u); } return ~crc;
    }
    private static bool Jpeg(byte[] d)
    {
        if (d.Length<12 || d[0]!=0xff || d[1]!=0xd8 || d[^2]!=0xff || d[^1]!=0xd9) return false;
        int p=2; bool marco=false, escaneo=false;
        while(p<d.Length-2)
        {
            if(d[p++]!=0xff)return false; while(p<d.Length && d[p]==0xff)p++;
            if(p>=d.Length-2)return false; int m=d[p++];
            if(m is 0 or 0xd8 or 0xd9 or >=0xd0 and <=0xd7)return false;
            if(p+2>d.Length)return false; int n=BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(p,2));
            if(n<2 || n>d.Length-p-2)return false;
            if(m is 0xc0 or 0xc1 or 0xc2){if(n<8 || BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(p+3,2))==0 || BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(p+5,2))==0)return false;marco=true;}
            p+=n; if(m!=0xda)continue; if(!marco || n<6)return false;escaneo=true;
            while(p<d.Length-2){if(d[p]!=0xff){p++;continue;}if(d[p+1]==0 || d[p+1] is >=0xd0 and <=0xd7){p+=2;continue;}break;}
        }
        return marco && escaneo && p==d.Length-2;
    }
    private static bool Office(byte[] datos, string extension)
    {
        if (!datos.AsSpan().StartsWith(new byte[]{0x50,0x4b,3,4}))return false;
        using var memoria=new MemoryStream(datos,false); using var zip=new ZipArchive(memoria,ZipArchiveMode.Read);
        if(zip.Entries.Count is <3 or >2048)return false;
        var nombres=new HashSet<string>(StringComparer.OrdinalIgnoreCase);long total=0;var buffer=new byte[8192];
        foreach(var e in zip.Entries)
        {
            var nombre=e.FullName;
            if(!nombres.Add(nombre)||nombre.StartsWith('/')||nombre.Contains('\\')||nombre.Contains(':')||nombre.Split('/').Any(s=>s is ".." or ".")||nombre.Any(char.IsControl)||nombre.Contains("vbaProject",StringComparison.OrdinalIgnoreCase)||nombre.Contains("/embeddings/",StringComparison.OrdinalIgnoreCase)||nombre.Contains("/activeX/",StringComparison.OrdinalIgnoreCase))return false;
            if(e.Length<0||e.Length>32L*1024*1024||total+e.Length>64L*1024*1024)return false;
            using var s=e.Open();long real=0;int n;while((n=s.Read(buffer,0,buffer.Length))!=0){real+=n;total+=n;if(real>e.Length||total>64L*1024*1024)return false;}if(real!=e.Length)return false;
        }
        var principal=extension==".docx"?"word/document.xml":"xl/workbook.xml";
        var tipo=extension==".docx"?"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml":"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml";
        var tipos=LeerXml(zip.GetEntry("[Content_Types].xml")); XNamespace ct="http://schemas.openxmlformats.org/package/2006/content-types";
        if(tipos?.Root?.Name!=ct+"Types"||!tipos.Root.Elements(ct+"Override").Any(x=>(string?)x.Attribute("PartName")=="/"+principal&&(string?)x.Attribute("ContentType")==tipo))return false;
        if(tipos.Root.Descendants().Attributes("ContentType").Any(x=>x.Value.Contains("macroEnabled",StringComparison.OrdinalIgnoreCase)||x.Value.Contains("vbaProject",StringComparison.OrdinalIgnoreCase)))return false;
        var relaciones=LeerXml(zip.GetEntry("_rels/.rels")); XNamespace rel="http://schemas.openxmlformats.org/package/2006/relationships";
        if(relaciones?.Root?.Name!=rel+"Relationships"||!relaciones.Root.Elements(rel+"Relationship").Any(x=>((string?)x.Attribute("Type"))?.EndsWith("/officeDocument",StringComparison.Ordinal)==true&&((string?)x.Attribute("Target"))?.TrimStart('/')==principal&&(string?)x.Attribute("TargetMode")!="External"))return false;
        var doc=LeerXml(zip.GetEntry(principal)); var ns=extension==".docx"?"http://schemas.openxmlformats.org/wordprocessingml/2006/main":"http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        return doc?.Root?.Name==XName.Get(extension==".docx"?"document":"workbook",ns);
    }
    private static XDocument? LeerXml(ZipArchiveEntry? entrada)
    {
        if(entrada==null||entrada.Length>8L*1024*1024)return null;using var stream=entrada.Open();using var lector=XmlReader.Create(stream,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=8L*1024*1024});return XDocument.Load(lector);
    }
}
