# SmartAgent

Кросплатформний застосунок для автоматизованого керування комп'ютерними
системами за допомогою великих мовних моделей (LLM).

## Автор

- **ПІБ:** Демчишин Т. Р.
- **Група:** ФеІ-36
- **Керівник:** ас. Галяткін О. О.
- **Рік виконання:** 2026
- **Тема курсової роботи**: Розробка кросплатформного інтелектуального агента для автоматизованого керування комп’ютерними системами

## Загальна інформація

- **Тип проєкту**: настільний застосунок для Windows та Linux
- **Мова і платформа**: C#, .NET 10
- **Інтерфейс**: Avalonia UI 12, CommunityToolkit.Mvvm (MVVM)
- **Локальна база даних**: SQLite (Microsoft.Data.Sqlite)
- **Мовні моделі**: OpenAI API та Anthropic Messages API
- **Системні оболонки**: Windows PowerShell 5.1 і Bash

## Опис функціоналу

- Багатокрокове виконання завдань природною мовою та обробка помилок.
- Запуск системних команд, перегляд каталогів і перевірка наявності файлів.
- Читання текстових файлів, пакетне створення каталогів і запис файлів.
- Перевірка команд, оцінювання ризиків та підтвердження операцій.
- Уточнення завдань, скасування виконання та відновлення розмов.
- Вибір провайдера й моделі, захищене зберігання API-ключів.

## Опис основних класів / файлів

У каталозі `src/` розміщено три проєкти:

- `SmartAgent.Core` — ядро агента, моделі та програмні інтерфейси.
- `SmartAgent.Infrastructure` — LLM, системні команди, файли, SQLite.
- `SmartAgent.Desktop` — графічний інтерфейс та реєстрація залежностей.

| Клас / файл                          | Призначення                        |
| ------------------------------------ | ---------------------------------- |
| `AgentRunner`                        | Цикл виконання завдання            |
| `AgentProtocol`, `RiskProtocol`      | Протоколи взаємодії з LLM          |
| `LlmSessionFactory`                  | Створення клієнтів мовних моделей  |
| `ProcessCommandExecutor`             | Запуск системних команд            |
| `ReadOnlyToolExecutor`               | Перегляд каталогів, читання файлів |
| `FileWriteExecutor`                  | Створення каталогів і запис файлів |
| `DefaultAgentCommandPolicy`          | Перевірка системних команд         |
| `ScopedToolPath`                     | Перевірка файлових шляхів          |
| `SqliteAgentHistoryStore`            | Збереження історії                 |
| `ApiKeyVaultFactory`                 | Вибір сховища API-ключів           |
| `ChatViewModel`, `SettingsViewModel` | Робота чату й налаштувань          |
| `SmartAgent.slnx`                    | Файл програмного рішення           |

## Вимоги до програмного середовища

- .NET 10 SDK для запуску з вихідного коду та збирання.
- Windows x64 із PowerShell 5.1 або Linux x64 із Bash і графічною сесією.
- Git для клонування репозиторію; інтернет-з'єднання та API-ключ провайдера.
- У Linux: бібліотеки X11, `secret-tool` (пакет `libsecret-tools` в Ubuntu)
  та доступне сховище Secret Service, наприклад GNOME Keyring.

## Запуск із вихідного коду

```bash
git clone https://github.com/kanijr/SmartAgent.git
cd SmartAgent
dotnet restore SmartAgent.slnx
dotnet run --project src/SmartAgent.Desktop
```

## Збирання автономних версій

Windows x64:

```powershell
dotnet publish src/SmartAgent.Desktop -c Release -r win-x64 --self-contained true -o publish/win-x64
```

Linux x64:

```bash
dotnet publish src/SmartAgent.Desktop -c Release -r linux-x64 --self-contained true -o publish/linux-x64
```

Запустіть `SmartAgent.Desktop.exe` у Windows або `SmartAgent.Desktop`
у Linux із відповідного каталогу публікації. Збірка містить .NET Runtime;
для перенесення застосунку потрібен весь каталог збірки.

## Інструкція для користувача

1. Відкрийте налаштування, виберіть провайдера та основну мовну модель.
2. Введіть API-ключ і збережіть налаштування. Модель аналізатора ризиків
   визначається автоматично.
3. Створіть новий чат і виберіть робочий каталог під полем введення.
4. Сформулюйте завдання природною мовою та натисніть «Надіслати».
5. Переглядайте картки операцій, їхні результати й оцінки ризиків.
   За потреби дозволяйте або відхиляйте операції та відповідайте на уточнення.
6. Для припинення роботи використовуйте кнопку скасування. Попередні
   розмови можна відкривати зі списку історії.

Приклад завдання: «Визнач поточну дату, версію ОС та обсяг оперативної пам'яті».

## Можливі проблеми та їх вирішення

- Не запускається збірка: перевірте ОС, архітектуру та наявність усіх файлів.
- Помилка API: перевірте ключ, провайдера, баланс і доступ до інтернету.
- Не зберігається ключ у Linux: перевірте `secret-tool` і розблокуйте сховище.
- Не відкривається вікно у Linux: перевірте графічну сесію та бібліотеки X11.
- Не виконується операція: перегляньте її результат, потік помилок та статус.

## Використані джерела

- [.NET](https://learn.microsoft.com/en-us/dotnet/core/introduction)
- [Avalonia UI](https://docs.avaloniaui.net/docs/get-started)
- [SQLite](https://www.sqlite.org/about.html)
- [PowerShell](https://learn.microsoft.com/en-us/powershell/scripting/overview)
- [DPAPI](https://learn.microsoft.com/en-us/dotnet/standard/security/how-to-use-data-protection)
- [Secret Service](https://specifications.freedesktop.org/secret-service/latest/)
- [Building effective agents](https://www.anthropic.com/research/building-effective-agents)
