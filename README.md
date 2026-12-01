# SmartAgent

Кросплатформний застосунок на C# та Avalonia UI для автоматизованого виконання завдань за допомогою ШІ. Підтримує системні команди, роботу з файлами, перевірку ризиків та історію чатів.

## Необхідне для роботи

- .NET 10 SDK — для запуску з вихідного коду та збирання.
- Windows x64 із PowerShell 5.1 або Linux x64 із Bash та графічним середовищем.
- Інтернет-з'єднання й API-ключ OpenAI або Anthropic.
- На Linux — бібліотеки Avalonia для X11 та доступне сховище Secret Service (наприклад, GNOME Keyring).
## Запуск із вихідного коду

У корені репозиторію:

```bash
dotnet restore SmartAgent.slnx
dotnet run --project src/SmartAgent.Desktop
```

Після запуску в налаштуваннях виберіть модель і введіть API-ключ.

## Збірки для Windows і Linux

**Windows x64:**

```bash
dotnet publish src/SmartAgent.Desktop -c Release -r win-x64 --self-contained true -o publish/win-x64
```

**Linux x64:**

```bash
dotnet publish src/SmartAgent.Desktop -c Release -r linux-x64 --self-contained true -o publish/linux-x64
```

Запускайте `SmartAgent.Desktop.exe` у Windows або `SmartAgent.Desktop` у Linux із відповідної папки. Публікація містить .NET Runtime; для перенесення застосунку потрібна вся папка збірки.
