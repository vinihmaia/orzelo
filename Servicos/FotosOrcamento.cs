using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Orzelo.Data;

namespace Orzelo.Servicos;

// Guarda cópias reduzidas das fotos de cada orçamento. As fotos originais não são alteradas.
public static class FotosOrcamento
{
    public const int Maximo = 4;
    private const int LadoMaximo = 1200;

    private static string Pasta(long orcamentoId) => Path.Combine(Banco.Pasta, "fotos", $"orcamento-{orcamentoId}");

    public static List<string> Listar(long orcamentoId) => Directory.Exists(Pasta(orcamentoId))
        ? Directory.GetFiles(Pasta(orcamentoId), "*.jpg").OrderBy(f => f).ToList()
        : new List<string>();

    // Abre a foto no tamanho pedido e na posição certa
    public static BitmapSource Abrir(string arquivo, int lado)
    {
        var foto = BitmapDecoder.Create(new Uri(arquivo), BitmapCreateOptions.IgnoreImageCache, BitmapCacheOption.OnLoad).Frames[0];
        double escala = Math.Min(1, (double)lado / Math.Max(foto.PixelWidth, foto.PixelHeight));
        var ajuste = new TransformGroup();
        ajuste.Children.Add(new ScaleTransform(escala, escala));
        ajuste.Children.Add(new RotateTransform(Giro(foto)));
        return new TransformedBitmap(foto, ajuste);
    }

    // Celulares salvam a foto deitada e anotam "gire 90 graus". Sem ler isso, ela apareceria de lado.
    private static double Giro(BitmapFrame foto)
    {
        try
        {
            return (foto.Metadata as BitmapMetadata)?.GetQuery("/app1/ifd/{ushort=274}") switch
            {
                (ushort)3 => 180,
                (ushort)6 => 90,
                (ushort)8 => 270,
                _ => 0
            };
        }
        catch { return 0; }   // formatos sem essa anotação, como PNG
    }

    // Deixa a pasta igual à lista: copia as fotos novas e apaga as que foram removidas
    public static void Sincronizar(long orcamentoId, List<string> fotos)
    {
        var guardadas = Listar(orcamentoId);
        int ordem = 0;
        foreach (var foto in fotos.Where(f => !guardadas.Contains(f)))
        {
            var jpg = new JpegBitmapEncoder { QualityLevel = 85 };
            jpg.Frames.Add(BitmapFrame.Create(Abrir(foto, LadoMaximo)));
            Directory.CreateDirectory(Pasta(orcamentoId));
            using var saida = File.Create(Path.Combine(Pasta(orcamentoId), $"{DateTime.Now.Ticks}-{ordem++}.jpg"));
            jpg.Save(saida);
        }
        foreach (var antiga in guardadas.Where(f => !fotos.Contains(f))) File.Delete(antiga);
    }

    public static void Excluir(long orcamentoId)
    {
        if (Directory.Exists(Pasta(orcamentoId))) Directory.Delete(Pasta(orcamentoId), recursive: true);
    }
}