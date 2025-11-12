# ToolboxVSIX - Расширение Visual Studio для Workflow Foundation

VSIX расширение для Visual Studio 2022, которое предоставляет интегрированное окно инструментов для работы с активностями Workflow Foundation (.NET Framework 4.5) и кастомными активностями.

## 🎯 Основные возможности

### ✅ Интегрированный тулбокс активностей
- **ToolboxControl** из `System.Activities.Presentation.Toolbox`
- Системные активности WF (.NET Framework 4.5)
- Кастомные активности из проектов решения
- Drag & Drop в WF Designer

### ✅ Интеллектуальное сканирование
- Автоматическое обнаружение проектов с XAML активностями
- Сканирование только при открытии XAML документа активности
- Поиск сборок активностей с префиксом "Activities.*"
- Проверка наличия сборок в папке Debug

### ✅ Система кэширования
- Структура: `Dictionary<string, Dictionary<string,List<Type>>>`
- Ключ 1: ID проекта
- Ключ 2: "ИмяСборки:ВерсияФайла"
- Значение: список типов активностей
- Thread-safe операции

### ✅ Отслеживание событий VS
- Мониторинг открытия/переключения документов
- Подписка на события сборки проекта
- Автоматическое сканирование после успешной сборки

### ✅ Пользовательский интерфейс
- Кнопка принудительного сканирования
- Предупреждения о необходимости сборки проекта
- Индикатор загрузки при сканировании
- Русскоязычный интерфейс

## 🏗️ Архитектура

### Основные компоненты

```
ToolboxVSIXPackage (главный пакет)
├── WorkflowToolWindow (окно инструментов)
│   └── WorkflowToolWindowControl (UI контрол с ToolboxControl)
├── Services/
│   ├── ProjectCacheService (кэширование проектов)
│   ├── ActivityScanningService (сканирование активностей)
│   ├── DocumentTrackingService (отслеживание документов)
│   └── BuildEventService (события сборки)
└── Commands/
    └── ShowToolWindowCommand (команда показа окна)
```

### Файловая структура

```
ToolboxVSIX/
├── source.extension.vsixmanifest          # Манифест расширения
├── ToolboxVSIX.csproj                     # Файл проекта
├── ToolboxVSIXPackage.cs                  # Главный пакет
├── VSCommandTable.vsct                    # Определение команд
├── Commands/
│   └── ShowToolWindowCommand.cs           # Команда показа окна
├── ToolWindows/
│   ├── WorkflowToolWindow.cs              # Окно инструментов
│   ├── WorkflowToolWindowControl.xaml     # UI разметка
│   └── WorkflowToolWindowControl.xaml.cs  # Код-behind
├── Services/
│   ├── IProjectCacheService.cs            # Интерфейс кэширования
│   ├── ProjectCacheService.cs             # Реализация кэширования
│   ├── IActivityScanningService.cs        # Интерфейс сканирования
│   ├── ActivityScanningService.cs         # Реализация сканирования
│   ├── IDocumentTrackingService.cs        # Интерфейс отслеживания
│   ├── DocumentTrackingService.cs         # Реализация отслеживания
│   └── BuildEventService.cs               # Сервис событий сборки
└── Resources/
    └── ShowToolWindowCommand.png           # Иконка команды
```

## 🔧 Технические требования

### Платформа
- **Visual Studio 2022**
- **.NET Framework 4.7.2**
- **Windows 10/11**

### Зависимости NuGet
```xml
<PackageReference Include="Microsoft.VisualStudio.SDK" Version="17.0.32112.339" />
<PackageReference Include="Microsoft.VSSDK.BuildTools" Version="17.13.2126" />
<PackageReference Include="System.Activities" Version="4.0.0" />
<PackageReference Include="System.Activities.Presentation" Version="4.0.0" />
<PackageReference Include="Microsoft.VisualStudio.Shell.Framework" Version="17.0.31902.203" />
<PackageReference Include="Microsoft.VisualStudio.OLE.Interop" Version="17.0.31902.203" />
<PackageReference Include="Microsoft.VisualStudio.Shell.Interop" Version="17.0.31902.203" />
```

## 🚀 Сборка и установка

### 1. Сборка расширения
```bash
# Клонируйте репозиторий
git clone <repository-url>
cd ToolboxVSIX

# Восстановите NuGet пакеты
nuget restore ToolboxVSIX.sln

# Соберите в Release режиме
msbuild ToolboxVSIX.sln /p:Configuration=Release
```

### 2. Установка
1. Найдите `ToolboxVSIX.vsix` в папке `bin/Release/`
2. Закройте все экземпляры Visual Studio
3. Запустите файл `.vsix` для установки
4. Перезапустите Visual Studio

### 3. Использование
1. Откройте решение с проектами WF активностей
2. Откройте XAML файл активности 
3. Перейдите в меню **View → Workflow Activities Toolbox**
4. Дождитесь автоматического сканирования активностей
5. Перетаскивайте активности из тулбокса в WF Designer

## 📋 Алгоритм работы

### Инициализация
1. **Запуск VS** → загрузка ToolboxVSIXPackage
2. **Регистрация сервисов** → создание всех компонентов
3. **Подписка на события** → отслеживание документов и сборки
4. **Сканирование решения** → поиск проектов с XAML активностями

### Основной сценарий
1. **Открытие XAML активности** → DocumentTrackingService определяет тип
2. **Запуск сканирования** → ActivityScanningService проверяет кэш
3. **Анализ зависимостей** → поиск ссылок на "Activities.*"
4. **Проверка сборок** → наличие в папке Debug
5. **Загрузка типов** → рефлексия для получения Activity типов
6. **Обновление UI** → добавление в ToolboxControl

### Обработка сборки
1. **События сборки** → BuildEventService получает уведомления
2. **Проверка контекста** → открыт ли XAML документ активности
3. **Автоматическое сканирование** → обновление активностей
4. **Скрытие предупреждений** → убираем сообщения о недостающих сборках

## 🎛️ Функции пользователя

### Основные операции
- **Автоматическое сканирование** при открытии XAML активности
- **Принудительное сканирование** кнопкой 🔄
- **Предупреждения** о необходимости сборки проекта
- **Drag & Drop** активностей в WF Designer

### Кэширование
- **Первое сканирование** → полный анализ зависимостей
- **Повторное открытие** → загрузка из кэша
- **Принудительное сканирование** → очистка кэша и пересканирование
- **Автоматическое обновление** после сборки проекта

## 🐛 Отладка

### Логирование
Все сообщения записываются в **Debug Output**:
```
[ToolboxVSIX.Package] INFO: Начало инициализации ToolboxVSIX
[ToolboxVSIX.ActivityScanning] INFO: Сканирование завершено. Найдено активностей: 5
[ToolboxVSIX.DocumentTracking] INFO: Открыт XAML документ активности
[ToolboxVSIX.BuildEvents] INFO: Сборка завершена успешно
```

### Типичные проблемы
1. **"Активности не найдены"** → Проверьте ссылки на "Activities.*" в проекте
2. **"Соберите проект"** → Выполните Build для создания сборок в Debug
3. **"Ошибка сканирования"** → Проверьте права доступа к файлам проекта

## 📊 Производительность

### Оптимизации
- **Ленивая загрузка** типов по требованию
- **Кэширование результатов** сканирования
- **Асинхронные операции** для не блокирования UI
- **Thread-safe доступ** к кэшу

### Ограничения
- Сканирование только при открытом XAML документе
- Поддержка только сборок с префиксом "Activities.*"
- Требует наличие сборок в папке Debug для загрузки типов

## 📝 Дальнейшие улучшения

### Планируемые функции
- [ ] Поддержка .NET Core/.NET 5+ проектов
- [ ] Настройки расширения (фильтры, папки сканирования)
- [ ] Интеграция с NuGet пакетами активностей
- [ ] Экспорт/импорт настроек кэша
- [ ] Поддержка Release сборок

### Известные ограничения
- Работает только с .NET Framework проектами
- Требует Visual Studio 2022
- Ограниченная поддержка проектов вне решения

## 👥 Разработка

Создано с использованием современных практик разработки VSIX расширений:
- Асинхронная инициализация пакета
- Dependency Injection паттерн для сервисов
- Event-driven архитектура
- Thread-safe операции
- Comprehensive error handling

---
**Автор:** Workflow Extensions Team  
**Версия:** 1.0  
**Лицензия:** MIT