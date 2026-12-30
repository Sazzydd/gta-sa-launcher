# GTA San Andreas Launcher

![Launcher](screenshot.png)

Лёгкий лаунчер для сборки GTA San Andreas (1.0 US Hoodlum + ModLoader, CLEO, SilentPatch и т.д.).

## Что умеет

- Запуск `gta_sa.exe` в один клик (кнопка **ИГРАТЬ**)
- Автопоиск папки с игрой (рядом с лаунчером, `D:\GTA_SA_CLEAN\GTA San Andreas`, стандартные пути Rockstar)
- Ручной выбор папки игры, запоминание пути в `%APPDATA%\GtaSaLauncher\config.json`
- Открытие папки игры в Проводнике
- Сворачивается на время игры и возвращается после выхода из неё
- Показывает, найдены ли `modloader.asi` и `CLEO.asi`

## Скриншот/интерфейс

Тёмное окно 780×470: шапка **SAN ANDREAS**, карточка с путём к игре и статусом, большая зелёная кнопка **ИГРАТЬ**, кнопки «Открыть папку», «Выбрать папку...», «Выход».

## Сборка

Нужен .NET 8 SDK (Windows x64):

```powershell
dotnet publish -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o publish
```

На выходе один самодостаточный `Launcher.exe` (~65 МБ), .NET устанавливать не нужно.

## Установка

Положить `Launcher.exe` в папку с игрой (рядом с `gta_sa.exe`) и запустить. Либо в любое место — лаунчер сам найдёт игру или предложит выбрать папку.

## Версия

`v1.0.0` — первый публичный релиз.
