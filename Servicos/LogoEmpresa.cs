using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Orzelo.Data;

namespace Orzelo.Servicos;

// Guarda uma cópia do logo do comércio. O arquivo original da pessoa não é alterado.
public static class LogoEmpresa
{
    private const int LadoMaximo = 600;   // suficiente para o PDF, sem ocupar muito espaço

    private static string Arquivo(long contaId) => Path.Combine(Banco.Pasta, "logos", $"conta-{contaId}.png");

    public static BitmapImage? Ler(long contaId)
    {
        string arquivo = Arquivo(contaId);
        if (!File.Exists(arquivo)) return null;

        var imagem = new BitmapImage();
        imagem.BeginInit();
        imagem.CacheOption = BitmapCacheOption.OnLoad;   // carrega tudo e solta o arquivo
        imagem.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
        imagem.UriSource = new Uri(arquivo);
        imagem.EndInit();
        return imagem;
    }

    public static void Salvar(long contaId, string origem)
    {
        BitmapSource imagem = BitmapDecoder
            .Create(new Uri(origem), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
        double escala = (double)LadoMaximo / Math.Max(imagem.PixelWidth, imagem.PixelHeight);
        if (escala < 1) imagem = new TransformedBitmap(imagem, new ScaleTransform(escala, escala));

        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(imagem));
        using var memoria = new MemoryStream();
        png.Save(memoria);   // primeiro na memória: se falhar, o logo antigo continua lá

        Directory.CreateDirectory(Path.GetDirectoryName(Arquivo(contaId))!);
        File.WriteAllBytes(Arquivo(contaId), memoria.ToArray());
    }

    public static void Remover(long contaId)
    {
        if (File.Exists(Arquivo(contaId))) File.Delete(Arquivo(contaId));
    }
}