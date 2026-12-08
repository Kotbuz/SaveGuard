using System;
using Velopack;

namespace SaveGuard.App;

/// <summary>
/// Точка входа приложения. Первым делом обрабатывает команды Velopack
/// (установка/обновление/удаление), затем запускает WPF-приложение.
/// </summary>
public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Velopack должен получить управление до инициализации WPF: он
        // обрабатывает хуки установщика (--veloapp-install и т.п.) и при
        // необходимости завершает процесс.
        VelopackApp.Build().Run();

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
