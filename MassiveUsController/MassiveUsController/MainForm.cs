using System.Diagnostics;
using System.Windows.Forms;

namespace MassiveUsController;

public class MainForm : Form
{
    private readonly TextBox roomUrlBox = new();
    private readonly NumericUpDown usersCountBox = new();
    private readonly Button startButton = new();
    private readonly Button stopButton = new();
    private readonly TextBox logsBox = new();

    private const int UsersPerContainer = 5;
    private const string DockerImage = "massiveus";

    public MainForm()
    {
        Text = "MassiveUs Controller";
        Width = 900;
        Height = 600;

        var roomLabel = new Label
        {
            Text = "Ссылка на комнату:",
            Left = 20,
            Top = 20,
            Width = 300
        };

        roomUrlBox.Left = 20;
        roomUrlBox.Top = 50;
        roomUrlBox.Width = 820;

        var usersLabel = new Label
        {
            Text = "Количество пользователей:",
            Left = 20,
            Top = 100,
            Width = 250
        };

        usersCountBox.Left = 20;
        usersCountBox.Top = 130;
        usersCountBox.Width = 120;
        usersCountBox.Minimum = 1;
        usersCountBox.Maximum = 500;
        usersCountBox.Value = 25;

        startButton.Text = "Собрать и запустить";
        startButton.Left = 20;
        startButton.Top = 185;
        startButton.Width = 190;
        startButton.Height = 40;
        startButton.Click += async (_, _) => await BuildAndStart();

        stopButton.Text = "Остановить всё";
        stopButton.Left = 230;
        stopButton.Top = 185;
        stopButton.Width = 180;
        stopButton.Height = 40;
        stopButton.Click += async (_, _) => await StopContainers();

        logsBox.Left = 20;
        logsBox.Top = 250;
        logsBox.Width = 820;
        logsBox.Height = 300;
        logsBox.Multiline = true;
        logsBox.ScrollBars = ScrollBars.Vertical;
        logsBox.ReadOnly = true;

        Controls.Add(roomLabel);
        Controls.Add(roomUrlBox);
        Controls.Add(usersLabel);
        Controls.Add(usersCountBox);
        Controls.Add(startButton);
        Controls.Add(stopButton);
        Controls.Add(logsBox);
    }

    private async Task BuildAndStart()
    {
        var roomUrl = roomUrlBox.Text.Trim();
        var usersCount = (int)usersCountBox.Value;

        if (string.IsNullOrWhiteSpace(roomUrl))
        {
            Log("Не указана ссылка на комнату.");
            return;
        }

        startButton.Enabled = false;

        try
        {
            var appDir = AppContext.BaseDirectory;
            var dockerfilePath = Path.Combine(appDir, "Dockerfile");
            var publishPath = Path.Combine(appDir, "publish");

            Log($"Рабочая папка: {appDir}");

            if (!File.Exists(dockerfilePath))
            {
                Log("Не найден Dockerfile рядом с exe.");
                return;
            }

            if (!Directory.Exists(publishPath))
            {
                Log("Не найдена папка publish рядом с exe.");
                return;
            }

            Log("Проверяю Docker...");
            var dockerCheck = await RunProcess("docker", "--version", appDir);

            if (dockerCheck.ExitCode != 0)
            {
                Log("Docker не найден или Docker Desktop не запущен.");
                Log(dockerCheck.Error);
                return;
            }

            Log("Собираю Docker-образ massiveus...");
            var build = await RunProcess("docker", $"build --no-cache -t {DockerImage} .", appDir);

            if (build.ExitCode != 0)
            {
                Log("Ошибка сборки образа:");
                Log(build.Error);
                return;
            }

            Log("Образ massiveus собран.");

            await StartContainers(roomUrl, usersCount, appDir);
        }
        finally
        {
            startButton.Enabled = true;
        }
    }

    private async Task StartContainers(string roomUrl, int usersCount, string appDir)
    {
        var containersCount = (int)Math.Ceiling(usersCount / (double)UsersPerContainer);

        Log($"Пользователей: {usersCount}");
        Log($"Контейнеров: {containersCount}");

        for (var i = 0; i < containersCount; i++)
        {
            var startIndex = i * UsersPerContainer + 1;
            var remaining = usersCount - i * UsersPerContainer;
            var usersInContainer = Math.Min(UsersPerContainer, remaining);
            var containerName = $"massiveus-{i + 1}";

            await RunProcess("docker", $"rm -f {containerName}", appDir);

            Log($"Запускаю {containerName}: пользователи {startIndex}–{startIndex + usersInContainer - 1}");

            var args =
                $"run -d " +
                $"--name {containerName} " +
                $"{DockerImage} " +
                $"\"{roomUrl}\" \"{startIndex}\" \"{usersInContainer}\"";

            var result = await RunProcess("docker", args, appDir);

            if (result.ExitCode != 0)
            {
                Log($"Ошибка запуска {containerName}:");
                Log(result.Error);
            }
            else
            {
                Log($"Запущен {containerName}: {result.Output.Trim()}");
            }
        }

        Log("Все контейнеры запущены.");
    }

    private async Task StopContainers()
    {
        var appDir = AppContext.BaseDirectory;

        Log("Останавливаю контейнеры massiveus-*...");

        var list = await RunProcess("docker", "ps -aq --filter name=massiveus-", appDir);

        var ids = list.Output.Split(
            '\n',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (ids.Length == 0)
        {
            Log("Контейнеры massiveus-* не найдены.");
            return;
        }

        foreach (var id in ids)
        {
            await RunProcess("docker", $"rm -f {id}", appDir);
            Log($"Остановлен контейнер: {id}");
        }

        Log("Готово.");
    }

    private async Task<ProcessResult> RunProcess(string fileName, string arguments, string workingDirectory)
    {
        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                WorkingDirectory = workingDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };

        process.Start();

        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();

        await process.WaitForExitAsync();

        return new ProcessResult(process.ExitCode, output, error);
    }

    private void Log(string text)
    {
        logsBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {text}{Environment.NewLine}");
    }

    private record ProcessResult(int ExitCode, string Output, string Error);
}