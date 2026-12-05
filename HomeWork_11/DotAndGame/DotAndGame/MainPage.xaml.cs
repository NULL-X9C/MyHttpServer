using DotAndGame.Services;

namespace DotAndGame;

public partial class MainPage : ContentPage
{
    private readonly TcpChatClient _client = new();
    public string UserName = string.Empty;

    public MainPage()
    {
        InitializeComponent();
        _client.MessageReceived += OnMessageReceived;
    }

    // Универсальный метод, который гарантированно рисует сообщение на экране
    private void AddMessageToScreen(string text)
    {
        MessagesStack.Children.Add(new Label
        {
            Text = text,
            TextColor = Colors.Black,
            FontSize = 16,
            Padding = new Thickness(8, 4)
        });
    }

    private async void ConnectButton_Clicked(
        object sender,
        EventArgs e)
    {
        UserName = UserNameEntry.Text?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(UserName))
        {
            await DisplayAlertAsync(
                "Ошибка",
                "Введите имя пользователя",
                "ОК");
            return;
        }

        try
        {
            await _client.ConnectAsync(
                "127.0.0.1",
                8888,
                UserName);

            UserNameLabel.Text = $"Пользователь: {UserName}";
            UserNameLabel.TextColor = Colors.Black;

            LoginLayout.IsVisible = false;
            ChatLayout.IsVisible = true;

            AddMessageToScreen($"Система: Вы вошли как {UserName}");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync(
                "Ошибка подключения",
                ex.Message,
                "ОК");
        }
    }

    private async void SendButton_Clicked(
        object sender,
        EventArgs e)
    {
        string message = MessageEntry.Text?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        try
        {
            await _client.SendMessageAsync(message);
            AddMessageToScreen($" я {UserName}: {message}");
            MessageEntry.Text = string.Empty;
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync(
                "Ошибка отправки",
                ex.Message,
                "ОК");
        }
    }

    private void OnMessageReceived(string message)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            AddMessageToScreen(message);
        });
    }
}
