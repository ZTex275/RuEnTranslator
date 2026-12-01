# RuEnTranslator

Офлайн-переводчик русский ↔ английский. Нейросетевые модели Marian (OPUS-MT) работают прямо на устройстве, текст не отправляется в интернет.

Поддерживаемые платформы:

- Web (Blazor Server) — для быстрой проверки и работы на сервере;
- Android и Windows — через MAUI Blazor Hybrid (проект `RuEnTranslator.Maui`).

## Как это устроено

- `src/RuEnTranslator.Core` — ядро: работа с ONNX Runtime, моделями Marian, SentencePiece, разбиение текста на предложения, кэш переводов.
- `src/RuEnTranslator.SharedUI` — общий интерфейс переводчика (Razor-компонент, стили, JS).
- `src/RuEnTranslator.Web` — веб-приложение Blazor Server.
- `src/RuEnTranslator.Maui` — мобильное/десктопное приложение MAUI Blazor Hybrid.
- `tests/RuEnTranslator.Tests` — модульные и интеграционные тесты.
- `scripts/fetch-models.sh` — загрузка квантованных моделей.

Решение `RuEnTranslator.sln` содержит ядро, общий UI, веб-версию и тесты. Для MAUI есть отдельное решение `RuEnTranslator.Mobile.sln`, потому что для его сборки нужен workload MAUI.

Модели:

- `Helsinki-NLP/opus-mt-ru-en`
- `Helsinki-NLP/opus-mt-en-ru`

Используются int8-квантованные ONNX-версии от `Xenova`, поэтому приложение работает на обычных телефонах без GPU.

## Требования

- .NET SDK 8.0
- Для Android/Windows: workload MAUI (`dotnet workload install maui`)
- Для Android: Android SDK и JDK 17
- `curl` для загрузки моделей

## Загрузка моделей

```bash
./scripts/fetch-models.sh
```

Скрипт скачает обе модели в `models/`. Можно указать другой каталог:

```bash
RUEN_MODELS_DIR=/path/to/models ./scripts/fetch-models.sh
```

Модели не хранятся в git (см. `.gitignore`), их нужно загрузить один раз.

## Веб-версия

```bash
dotnet run --project src/RuEnTranslator.Web
```

Откройте http://localhost:5000. Каталог моделей по умолчанию — `models/` в корне репозитория, переопределяется переменной `RUEN_MODELS_DIR`.

## Тесты

```bash
dotnet test tests/RuEnTranslator.Tests/RuEnTranslator.Tests.csproj
```

Интеграционные тесты перевода пропускаются, если модели не загружены.

## Android и Windows

Перед сборкой загрузите модели: MAUI-проект упаковывает их в приложение.

```bash
dotnet build src/RuEnTranslator.Maui/RuEnTranslator.Maui.csproj -f net8.0-android
```

На Windows дополнительно доступен target `net8.0-windows10.0.19041.0`:

```bash
dotnet build src/RuEnTranslator.Maui/RuEnTranslator.Maui.csproj -f net8.0-windows10.0.19041.0
```

При сборке модели упаковываются в приложение как ресурсы и при первом запуске копируются во внутренний каталог данных. Поэтому APK получается крупным (около 220 МБ моделей), зато перевод полностью офлайн.

Release APK:

```bash
dotnet publish src/RuEnTranslator.Maui/RuEnTranslator.Maui.csproj \
  -c Release -f net8.0-android -p:AndroidPackageFormat=apk
```

## Автоматическая сборка APK в GitHub Actions

Файл `.github/workflows/android-apk.yml` собирает APK автоматически:

- при push в `master`/`main` и в pull request — APK доступен как артефакт сборки;
- при push тега вида `v1.0.0` — APK дополнительно прикрепляется к GitHub Release;
- при публикации релиза (Release → Publish release) — APK собирается из тега и прикрепляется к этому релизу;
- вручную через вкладку Actions (Run workflow).

Workflow имеет права `contents: write`, без них прикрепление APK к релизу падает с ошибкой доступа.

Workflow сам ставит .NET 8 и workload `maui-android`, кэширует NuGet и модели, скачивает модели через `scripts/fetch-models.sh` и публикует APK. Модели в репозиторий не коммитятся.

Скачать готовый APK: вкладка Actions → нужный запуск → раздел Artifacts → `RuEnTranslator-apk`.

## Ограничения

- Перевод идёт по предложениям; очень длинные тексты разбиваются на части.
- Качество зависит от моделей OPUS-MT: это быстрый компактный вариант, а не большая языковая модель.
- Первый перевод после запуска медленнее: модель загружается в память.

## Лицензии моделей

Модели OPUS-MT распространяются под лицензией CC-BY-4.0. Перед публикацией приложения проверьте условия для выбранного способа распространения.
