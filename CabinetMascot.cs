using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PacDancegameDemo;

internal enum MascotPose { Dance, Clear, FullCombo, Failed }

internal sealed class CabinetMascot
{
    private readonly ScaleTransform scale = new(1, 1);
    private readonly RotateTransform tilt = new();
    private readonly TranslateTransform hop = new();
    private readonly Image sprite;

    public Grid View { get; } = new() { IsHitTestVisible = false };

    public CabinetMascot(ImageSource art, double width, double height)
    {
        View.Width = width;
        View.Height = height;
        sprite = new Image { Source = art, Stretch = Stretch.Uniform, Margin = new(9),
            RenderTransformOrigin = new(.5, .78) };
        sprite.RenderTransform = new TransformGroup { Children = { scale, tilt, hop } };
        View.Children.Add(sprite);
    }

    public void Draw(double beat, MascotPose pose = MascotPose.Dance)
    {
        double pulse = Math.Pow(Math.Max(0, Math.Cos(beat * Math.Tau)), 2);
        bool motion = SystemParameters.ClientAreaAnimation;
        if (pose == MascotPose.Failed)
        {
            scale.ScaleX = 1; scale.ScaleY = .93;
            tilt.Angle = -13; hop.X = 0; hop.Y = 4;
            sprite.Opacity = .62;
            return;
        }
        sprite.Opacity = 1;
        scale.ScaleX = motion ? 1 - pulse * .055 : 1;
        scale.ScaleY = motion ? 1 + pulse * .045 : 1;
        tilt.Angle = pose == MascotPose.FullCombo ? 10 + (motion ? 8 * Math.Sin(beat * Math.PI) : 0)
            : motion ? 10 * Math.Sin(beat * Math.PI) : 0;
        hop.X = motion ? 7 * Math.Sin(beat * Math.PI) : 0;
        hop.Y = motion ? -pulse * (pose == MascotPose.FullCombo ? 24 : pose == MascotPose.Clear ? 15 : 11) : 0;
    }
}
