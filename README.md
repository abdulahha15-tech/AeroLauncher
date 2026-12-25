<img height="1080" alt="Header" src="https://github.com/user-attachments/assets/4aa8ae4c-2e7c-4649-9f8d-a1a04d68182a" />

<p align="center">
  <h2>Лаунчер, выполненный в стиле Frutiger Aero</h2>
</p>

## Исходный код

Весь исходный код лаунчера открыт и лежит в папке [`src`](src). Лаунчер написан на C# (WPF, .NET Framework 4.x) и собирается стандартным компилятором Windows — сторонние библиотеки не нужны.

Что где находится:

- `src/AeroMainWindow.cs` — главное окно и весь интерфейс: вкладки, чат, настройки, анимации
- `src/UI/Aero.xaml` — разметка интерфейса в стиле Frutiger Aero
- `src/MainViewModel.cs` — состояние лаунчера: версии, аккаунты, сборки, моды
- `src/ChatService.cs` — чат с игроками (переписка через ntfy.sh) и особый контакт «Аэро»
- `src/AeroChatBrain.cs`, `src/MiniAi.cs` — локальный мини-ИИ Аэро: отвечает офлайн, без нейросети в интернете
- `src/AeroModpackService.cs` — сборка мод-паков по просьбе игрока: поиск на Modrinth и установка модов
- `src/ModrinthService.cs`, `src/ModService.cs`, `src/PartnerMods.cs` — каталог модов и партнёрские моды
- `src/LaunchService.cs`, `src/RuntimeService.cs`, `src/VersionService.cs` — загрузка версий, Java и запуск Minecraft
- `src/MicrosoftAuth.cs` — вход по лицензии Microsoft
- `src/UpdateService.cs`, `src/UpdatePrompt.cs` — автообновление лаунчера
- `src/NewsHub.cs`, `src/NewsService.cs` — новости
- `src/Admin/` — админ-панель AeroAdmin: публикация новостей и обновлений
- `Assets/` — ресурсы: логотип, звуки, картинки новостей, `UI/Aero.xaml`, `UI/intents.tsv`

## Сборка

Нужны только Windows и .NET Framework 4.x (компилятор `csc.exe` уже есть в системе: `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`).

```powershell
powershell -ExecutionPolicy Bypass -File src\build.ps1
```

Скрипт соберёт `dist\AeroLauncher.exe` и положит рядом папку `Assets` с ресурсами. Запуск:

```powershell
.\dist\AeroLauncher.exe
```

Если исходники лежат в другом месте, папку с ресурсами можно указать явно:

```powershell
powershell -ExecutionPolicy Bypass -File src\build.ps1 -OutputDir dist -AssetsSource Assets
```

Админ-панель собирается отдельно:

```powershell
powershell -ExecutionPolicy Bypass -File src\Admin\build-admin.ps1
```

## Готовые сборки

Готовые версии лаунчера — в разделе [Releases](../../releases).
