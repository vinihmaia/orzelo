using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Orzelo.Telas;

// O logo, com dois efeitos: Abrir (se desenha) e Girar (carregando)
public partial class LogoOrzelo : UserControl
{
    public LogoOrzelo() => InitializeComponent();

    // Respeita quem desligou as animações nas configurações do Windows
    private static bool PodeAnimar => SystemParameters.ClientAreaAnimation;

    // O logo se desenha: primeiro o anel, depois o Z
    public void Abrir(Action? aoTerminar = null)
    {
        Parar();
        if (!PodeAnimar) { aoTerminar?.Invoke(); return; }

        // Truque do tracejado: a linha vira um traço longo + um espaço longo.
        // Deslocando o traço aos poucos, parece que alguém está desenhando.
        Anel.StrokeDashArray = new DoubleCollection { 20, 22 };
        Letra.StrokeDashArray = new DoubleCollection { 10, 12 };
        Letra.StrokeDashOffset = 11;   // começa escondida

        var suave = new CubicEase { EasingMode = EasingMode.EaseOut };   // rápido no início, suave no fim
        var umSegundo = TimeSpan.FromSeconds(1);

        Anel.BeginAnimation(Shape.StrokeDashOffsetProperty,
            new DoubleAnimation(21, 0, umSegundo) { EasingFunction = suave });
        Giro.BeginAnimation(RotateTransform.AngleProperty,
            new DoubleAnimation(-180, 0, umSegundo) { EasingFunction = suave });

        var desenharZ = new DoubleAnimation(11, 0, TimeSpan.FromMilliseconds(500))
        {
            BeginTime = TimeSpan.FromMilliseconds(750), EasingFunction = suave
        };
        desenharZ.Completed += (s, e) => aoTerminar?.Invoke();
        Letra.BeginAnimation(Shape.StrokeDashOffsetProperty, desenharZ);
    }

    // O anel gira até alguém chamar Parar()
    public void Girar()
    {
        Parar();
        Anel.StrokeDashArray = new DoubleCollection { 13.5, 6.05 };   // abre um vão no anel
        if (!PodeAnimar) return;
        Giro.BeginAnimation(RotateTransform.AngleProperty,
            new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.1)) { RepeatBehavior = RepeatBehavior.Forever });
    }

    // Volta ao logo completo e parado
    public void Parar()
    {
        Anel.BeginAnimation(Shape.StrokeDashOffsetProperty, null);   // null = cancela a animação
        Letra.BeginAnimation(Shape.StrokeDashOffsetProperty, null);
        Giro.BeginAnimation(RotateTransform.AngleProperty, null);
        Anel.StrokeDashArray = null;
        Letra.StrokeDashArray = null;
        Letra.StrokeDashOffset = 0;
    }
}