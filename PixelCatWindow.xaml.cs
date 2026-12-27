using System;
using System.Windows;

namespace DesktopSeasons;

public partial class PixelCatWindow : Window
{
    private const double CatScale = 1.0 / 1.7;
    private const double CatWidth = 160 * CatScale;
    private const double CatHeight = 130 * CatScale;
    private readonly PetMotion motion = new(PetSpecies.Cat, CatWidth, CatHeight);
    private readonly PetInteraction interaction;
    private bool paused;

    public bool InteractionEnabled { get => interaction.Enabled; set => interaction.Enabled = value; }

    public bool LowResourceMode
    {
        get => motion.LowResourceMode;
        set => motion.LowResourceMode = value;
    }

    public void SetPaused(bool value)
    {
        paused = value;
        interaction.SetPaused(value);
        motion.SetPaused(value);
    }

    public PixelCatWindow()
    {
        InitializeComponent();
        OverlayWindow.Configure(this, pet: true);
        CatCanvas.Children.Add(motion.Visual);
        interaction = new PetInteraction(this, CatCanvas, CatWidth);
        motion.Interaction = interaction;

        Loaded += (_, _) =>
        {
            double floorY = SystemParameters.WorkArea.Bottom - Top - CatHeight;
            motion.Start(this, Math.Max(10, Width * 0.2), floorY, paused);
        };
        Closed += (_, _) => motion.Stop();
    }
}
