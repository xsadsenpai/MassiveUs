using Microsoft.Playwright;

string roomUrl;
int startIndex;
int count;

const string SilentAudioPath = "/tmp/silence.wav";

CreateSilentWav(SilentAudioPath);

if (args.Length >= 3)
{
    roomUrl = args[0];
    startIndex = int.Parse(args[1]);
    count = int.Parse(args[2]);
}
else
{
    Console.Write("Ссылка на комнату: ");
    roomUrl = Console.ReadLine() ?? "";

    Console.Write("Начальный номер пользователя: ");
    startIndex = int.Parse(Console.ReadLine() ?? "1");

    Console.Write("Количество внешних пользователей, максимум 5: ");
    count = int.Parse(Console.ReadLine() ?? "1");
}

if (string.IsNullOrWhiteSpace(roomUrl))
{
    Console.WriteLine("Не указана ссылка на комнату.");
    return;
}

if (count < 1 || count > 5)
{
    Console.WriteLine("Количество должно быть от 1 до 5.");
    return;
}

using var playwright = await Playwright.CreateAsync();

var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
{
    Headless = true,
    Args =
    [
        "--use-fake-ui-for-media-stream",
        "--use-fake-device-for-media-stream",
        $"--use-file-for-fake-audio-capture={SilentAudioPath}",
        "--autoplay-policy=no-user-gesture-required",
        "--no-sandbox",
        "--disable-dev-shm-usage",
        "--mute-audio"
    ]
});

for (var i = 0; i < count; i++)
{
    var userNumber = startIndex + i;
    var displayName = $"Damir Islamov {userNumber}";

    var context = await browser.NewContextAsync(new BrowserNewContextOptions
    {
        Permissions = ["camera", "microphone"],
        Locale = "ru-RU"
    });

    var page = await context.NewPageAsync();

    Console.WriteLine($"Открываю пользователя {userNumber}: {displayName}");

    await page.GotoAsync(roomUrl, new PageGotoOptions
    {
        WaitUntil = WaitUntilState.DOMContentLoaded,
        Timeout = 60000
    });

    await page.WaitForTimeoutAsync(3000);

    await TryFillName(page, displayName, userNumber);
    await TryJoin(page, userNumber);

    Console.WriteLine($"Пользователь {userNumber} обработан.");

    await page.WaitForTimeoutAsync(3000);
}

Console.WriteLine("Участники запущены.");
await Task.Delay(Timeout.Infinite);

static async Task TryFillName(IPage page, string displayName, int userNumber)
{
    var selectors = new[]
    {
        "input[name='name']",
        "input[placeholder*='имя' i]",
        "input[placeholder*='name' i]",
        "input[placeholder*='например' i]",
        "input[type='text']"
    };

    foreach (var selector in selectors)
    {
        try
        {
            var locator = page.Locator(selector).First;

            if (await locator.CountAsync() > 0 && await locator.IsVisibleAsync())
            {
                await locator.FillAsync(displayName);
                Console.WriteLine($"[{userNumber}] Имя введено.");
                return;
            }
        }
        catch
        {
        }
    }

    Console.WriteLine($"[{userNumber}] Поле имени не найдено.");
}

static async Task TryJoin(IPage page, int userNumber)
{
    var buttonTexts = new[]
    {
        "Продолжить",
        "Присоединиться",
        "Join the conference",
        "Continue",
        "Join",
        "Join meeting",
        "Войти",
        "Войти в конференцию",
        "Подключиться"
    };

    for (var step = 1; step <= 4; step++)
    {
        var clicked = false;

        foreach (var text in buttonTexts)
        {
            try
            {
                var locator = page.GetByRole(AriaRole.Button, new()
                {
                    Name = text,
                    Exact = false
                }).First;

                if (await locator.CountAsync() > 0 && await locator.IsVisibleAsync())
                {
                    await locator.ClickAsync();

                    Console.WriteLine($"[{userNumber}] Шаг {step}: нажата кнопка: {text}");

                    await page.WaitForTimeoutAsync(7000);

                    clicked = true;
                    break;
                }
            }
            catch
            {
            }
        }

        if (!clicked)
        {
            Console.WriteLine($"[{userNumber}] Шаг {step}: кнопка не найдена.");
            break;
        }
    }

    await TryEnableMicAfterJoin(page, userNumber);
}

static async Task TryEnableMicAfterJoin(IPage page, int userNumber)
{
    await page.WaitForTimeoutAsync(5000);

    var micButtons = new[]
    {
        "Включить микрофон",
        "Микрофон выключен",
        "Unmute",
        "Turn on microphone",
        "Microphone is off"
    };

    foreach (var text in micButtons)
    {
        try
        {
            var button = page.GetByRole(AriaRole.Button, new()
            {
                Name = text,
                Exact = false
            }).First;

            if (await button.CountAsync() > 0 && await button.IsVisibleAsync())
            {
                await button.ClickAsync();

                Console.WriteLine($"[{userNumber}] Микрофон включён после входа.");

                return;
            }
        }
        catch
        {
        }
    }

    Console.WriteLine($"[{userNumber}] Кнопка включения микрофона после входа не найдена.");
}

static void CreateSilentWav(string path)
{
    const int sampleRate = 48000;
    const short bitsPerSample = 16;
    const short channels = 1;
    const int seconds = 300;

    var samples = sampleRate * seconds;
    var byteRate = sampleRate * channels * bitsPerSample / 8;
    var blockAlign = (short)(channels * bitsPerSample / 8);
    var dataSize = samples * blockAlign;

    using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
    using var bw = new BinaryWriter(fs);

    bw.Write("RIFF".ToCharArray());
    bw.Write(36 + dataSize);
    bw.Write("WAVE".ToCharArray());

    bw.Write("fmt ".ToCharArray());
    bw.Write(16);
    bw.Write((short)1);
    bw.Write(channels);
    bw.Write(sampleRate);
    bw.Write(byteRate);
    bw.Write(blockAlign);
    bw.Write(bitsPerSample);

    bw.Write("data".ToCharArray());
    bw.Write(dataSize);

    for (var i = 0; i < dataSize; i++)
        bw.Write((byte)0);
}