using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orzelo.Servicos;

public static class Impressao
{
    // Abre a janela da impressora. Devolve false se a pessoa cancelar.
    public static async Task<bool> Imprimir(DocumentoPdf documento)
    {
        var dialogo = new PrintDialog();
        if (dialogo.ShowDialog() != true) return false;

        var imagens = await Task.Run(() => documento.GerarPaginas(300));   // 300 = qualidade de impressora
        double largura = dialogo.PrintableAreaWidth, altura = dialogo.PrintableAreaHeight;
        var folhas = new FixedDocument();
        folhas.DocumentPaginator.PageSize = new Size(largura, altura);
        foreach (var png in imagens)
        {
            var folha = new FixedPage { Width = largura, Height = altura };
            folha.Children.Add(new Image { Source = Abrir(png), Width = largura, Height = altura, Stretch = Stretch.Uniform });
            folhas.Pages.Add(new PageContent { Child = folha });
        }
        dialogo.PrintDocument(folhas.DocumentPaginator, documento.Titulo);
        return true;
    }

    private static BitmapImage Abrir(byte[] png)
    {
        var imagem = new BitmapImage();
        imagem.BeginInit();
        imagem.CacheOption = BitmapCacheOption.OnLoad;
        imagem.StreamSource = new MemoryStream(png);
        imagem.EndInit();
        return imagem;
    }
}