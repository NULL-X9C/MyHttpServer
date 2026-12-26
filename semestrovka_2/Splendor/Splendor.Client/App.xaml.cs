namespace Splendor.Client;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
    }

    public static void QuitGame()
    {
        if (Current is { } app)
            app.Dispatcher.Dispatch(app.Quit);
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        return new Window(new MainPage()) { Title = "Splendor" };
    }
}
