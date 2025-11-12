using System;
using System.Activities;
using System.Activities.Presentation.Toolbox;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Activities.Debug.Main;
using Microsoft.VisualStudio.Shell;
using ToolboxVSIX.Services;

namespace ToolboxVSIX.ToolWindows
{
    /// <summary>
    /// Пользовательский контрол для окна инструментов Workflow
    /// </summary>
    public partial class WorkflowToolWindowControl : UserControl
    {
        private ToolboxControl _toolboxControl;
        private IActivityScanningService _scanningService;
        private IDocumentTrackingService _documentTrackingService;
        private IProjectCacheService _cacheService;
        private ToolboxCategory _systemCategory;
        private ToolboxCategory _customCategory;
        private IServiceProvider _serviceProvider;

        public WorkflowToolWindowControl() : this(ServiceProvider.GlobalProvider)
        {
        }

        public WorkflowToolWindowControl(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
            
            InitializeComponent();
            InitializeServices();
            InitializeToolbox();
            
            // SubscribeToEvents() вызывается в InitializeServices() после получения сервисов
        }

        #region Инициализация

        /// <summary>
        /// Инициализация сервисов
        /// </summary>
        private void InitializeServices()
        {
            try
            {
                LogInfo($"Начало инициализации сервисов. ServiceProvider: {_serviceProvider?.GetType().Name}");
                
                // Сначала пробуем получить сервисы через стандартный ServiceProvider
                _cacheService = _serviceProvider.GetService(typeof(IProjectCacheService)) as IProjectCacheService;
                _scanningService = _serviceProvider.GetService(typeof(IActivityScanningService)) as IActivityScanningService;
                _documentTrackingService = _serviceProvider.GetService(typeof(IDocumentTrackingService)) as IDocumentTrackingService;
                
                LogInfo($"Стандартные сервисы: Cache={_cacheService != null}, Scanning={_scanningService != null}, DocumentTracking={_documentTrackingService != null}");
                
                // Если сервисы null, пробуем получить их напрямую из пакета
                if (_cacheService == null || _scanningService == null || _documentTrackingService == null)
                {
                    LogInfo("Попытка получить сервисы напрямую из пакета...");
                    var toolboxPackage = _serviceProvider as ToolboxVSIXPackage;
                    if (toolboxPackage != null)
                    {
                        _cacheService = toolboxPackage.CacheService;
                        _scanningService = toolboxPackage.ScanningService;
                        _documentTrackingService = toolboxPackage.DocumentTrackingService;
                        
                        LogInfo($"Прямые сервисы: Cache={_cacheService != null}, Scanning={_scanningService != null}, DocumentTracking={_documentTrackingService != null}");
                    }
                    else
                    {
                        // Попробуем найти пакет через GlobalProvider
                        LogInfo("Поиск пакета через GlobalProvider...");
                        var globalToolboxPackage = ServiceProvider.GlobalProvider.GetService(typeof(ToolboxVSIXPackage)) as ToolboxVSIXPackage;
                        if (globalToolboxPackage != null)
                        {
                            _cacheService = globalToolboxPackage.CacheService;
                            _scanningService = globalToolboxPackage.ScanningService;
                            _documentTrackingService = globalToolboxPackage.DocumentTrackingService;
                            
                            LogInfo($"Глобальные сервисы: Cache={_cacheService != null}, Scanning={_scanningService != null}, DocumentTracking={_documentTrackingService != null}");
                        }
                    }
                }
                
                // Подписываемся на события если сервисы получены
                if (_cacheService != null || _scanningService != null || _documentTrackingService != null)
                {
                    SubscribeToEvents();
                }
                
                LogInfo($"Итоговые сервисы: Cache={_cacheService != null}, Scanning={_scanningService != null}, DocumentTracking={_documentTrackingService != null}");
            }
            catch (Exception ex)
            {
                LogError($"Ошибка инициализации сервисов: {ex.Message}");
            }
        }

        /// <summary>
        /// Инициализация ToolboxControl
        /// </summary>
        private void InitializeToolbox()
        {
            try
            {
                _toolboxControl = new ToolboxControl();
                
                // Настройка базовых свойств (используем стиль по умолчанию)
                // _toolboxControl.CategoryItemStyle = найти стиль через Resources если нужно
                
                // Создание категорий
                CreateCategories();
                
                // Добавление системных активностей
                AddSystemActivities();
                
                // Добавляем ToolboxControl в контейнер
                ToolboxContainer.Child = _toolboxControl;
                
                // Показываем панель "Нет активностей" по умолчанию
                ShowNoActivitiesPanel();
            }
            catch (Exception ex)
            {
                LogError($"Ошибка инициализации ToolboxControl: {ex.Message}");
                ShowError("Ошибка инициализации тулбокса");
            }
        }

        /// <summary>
        /// Создание категорий активностей
        /// </summary>
        private void CreateCategories()
        {
            // Системные активности .NET Framework 4.5
            _systemCategory = new ToolboxCategory("Системные активности");
            _toolboxControl.Categories.Add(_systemCategory);

            // Пользовательские активности
            _customCategory = new ToolboxCategory("Пользовательские активности");
            _toolboxControl.Categories.Add(_customCategory);
        }

        /// <summary>
        /// Добавление стандартных системных активностей WF
        /// </summary>
        private void AddSystemActivities()
        {
            try
            {
                // Базовые активности управления потоком
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.Sequence), "Sequence"));
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.Flowchart), "Flowchart"));
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.Parallel), "Parallel"));
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.ParallelForEach<>), "ParallelForEach"));

                // Условные активности
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.If), "If"));
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.Switch<>), "Switch"));

                // Циклы
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.While), "While"));
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.DoWhile), "DoWhile"));
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.ForEach<>), "ForEach"));

                // Присваивание и переменные
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.Assign), "Assign"));
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.Assign<>), "Assign<T>"));

                // Обработка исключений
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.TryCatch), "TryCatch"));
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.Throw), "Throw"));
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.Rethrow), "Rethrow"));

                // Транзакции
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.TransactionScope), "TransactionScope"));
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.CompensableActivity), "CompensableActivity"));

                // Отмена и задержка
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.CancellationScope), "CancellationScope"));
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.Delay), "Delay"));

                // Коллекции
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.AddToCollection<>), "AddToCollection"));
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.RemoveFromCollection<>), "RemoveFromCollection"));
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.ExistsInCollection<>), "ExistsInCollection"));
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.ClearCollection<>), "ClearCollection"));

                // Flowchart активности
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.FlowDecision), "FlowDecision"));
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.FlowSwitch<>), "FlowSwitch"));

                // Интеропы
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.InvokeMethod), "InvokeMethod"));
                _systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.InvokeDelegate), "InvokeDelegate"));

                // Завершение
                //_systemCategory.Add(new ToolboxItemWrapper(typeof(System.Activities.Statements.Terminate), "Terminate"));

                LogInfo($"Добавлено {_systemCategory.Tools.Count} системных активностей");
            }
            catch (Exception ex)
            {
                LogError($"Ошибка добавления системных активностей: {ex.Message}");
            }
        }

        /// <summary>
        /// Подписка на события
        /// </summary>
        private void SubscribeToEvents()
        {
            try
            {
                if (_scanningService != null)
                {
                    _scanningService.ScanCompleted += OnScanCompleted;
                    _scanningService.MissingAssembliesDetected += OnMissingAssembliesDetected;
                }

                if (_documentTrackingService != null)
                {
                    _documentTrackingService.WorkflowDocumentOpened += OnWorkflowDocumentOpened;
                    _documentTrackingService.DocumentChanged += OnDocumentChanged;
                }
            }
            catch (Exception ex)
            {
                LogError($"Ошибка подписки на события: {ex.Message}");
            }
        }

        #endregion

        #region Обработчики событий UI

        /// <summary>
        /// Принудительное сканирование
        /// </summary>
        private async void ForceRescanButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_documentTrackingService?.CurrentProjectPath == null)
                {
                    ShowWarning("Откройте XAML файл активности для сканирования проекта");
                    return;
                }

                ShowLoadingPanel();
                HideWarning();

                ForceRescanButton.IsEnabled = false;

                await _scanningService.ScanProjectAsync(_documentTrackingService.CurrentProjectPath, forceRescan: true);
            }
            catch (Exception ex)
            {
                LogError($"Ошибка принудительного сканирования: {ex.Message}");
                ShowError("Ошибка при сканировании проекта");
            }
            finally
            {
                ForceRescanButton.IsEnabled = true;
                HideLoadingPanel();
            }
        }

        /// <summary>
        /// Закрытие предупреждения
        /// </summary>
        private void CloseWarningButton_Click(object sender, RoutedEventArgs e)
        {
            HideWarning();
        }

        #endregion

        #region Обработчики событий сервисов

        /// <summary>
        /// Событие завершения сканирования
        /// </summary>
        private void OnScanCompleted(object sender, ScanCompletedEventArgs e)
        {
            ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
            {
                await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();

                try
                {
                    if (e.Success && e.DiscoveredActivities?.Count > 0)
                    {
                        List<Type> types = new List<Type> { typeof(MakeScreenshot)};
                        //UpdateCustomActivities(e.DiscoveredActivities);
                        UpdateCustomActivities(types);
                        ShowToolbox();
                        HideWarning();
                        
                        LogInfo($"Сканирование завершено. Найдено активностей: {e.DiscoveredActivities.Count}");
                    }
                    else if (e.Success)
                    {
                        // Успешно, но активности не найдены
                        ClearCustomActivities();
                        if (_systemCategory.Tools.Count > 0)
                        {
                            ShowToolbox(); // Показываем хотя бы системные активности
                        }
                        else
                        {
                            ShowNoActivitiesPanel();
                        }
                        
                        LogInfo("Сканирование завершено. Пользовательские активности не найдены");
                    }
                    else
                    {
                        LogError($"Ошибка сканирования: {e.Error?.Message}");
                        ShowError("Ошибка сканирования проекта");
                    }
                }
                catch (Exception ex)
                {
                    LogError($"Ошибка обработки результатов сканирования: {ex.Message}");
                }
            });
        }

        /// <summary>
        /// Событие обнаружения отсутствующих сборок
        /// </summary>
        private void OnMissingAssembliesDetected(object sender, MissingAssembliesEventArgs e)
        {
            ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
            {
                await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                ShowWarning(e.Message);
            });
        }

        /// <summary>
        /// Событие открытия XAML документа активности
        /// </summary>
        private void OnWorkflowDocumentOpened(object sender, WorkflowDocumentEventArgs e)
        {
            ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
            {
                await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                
                // Запускаем сканирование для нового проекта
                if (!string.IsNullOrEmpty(e.ProjectPath))
                {
                    ShowLoadingPanel();
                    
                    try
                    {
                        await _scanningService.ScanProjectAsync(e.ProjectPath, forceRescan: false);
                    }
                    catch (Exception ex)
                    {
                        LogError($"Ошибка автоматического сканирования: {ex.Message}");
                        HideLoadingPanel();
                    }
                }
            });
        }

        /// <summary>
        /// Событие изменения документа
        /// </summary>
        private void OnDocumentChanged(object sender, DocumentChangedEventArgs e)
        {
            ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
            {
                await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                
                if (!e.IsWorkflowDocument)
                {
                    // Скрыть предупреждения при переключении на не-WF документ
                    HideWarning();
                }
            });
        }

        #endregion

        #region Работа с UI

        /// <summary>
        /// Обновить пользовательские активности в тулбоксе
        /// </summary>
        private void UpdateCustomActivities(List<Type> activities)
        {
            try
            {
                if (activities == null || activities.Count == 0)
                {
                    LogInfo("Нет активностей для обновления");
                    return;
                }

                LogInfo($"Начало обновления активностей. Всего найдено: {activities.Count}");

                // Группируем активности по namespace
                var activitiesByNamespace = activities
                    .GroupBy(a => a.Namespace ?? "Default")
                    .OrderBy(g => g.Key)
                    .ToList();

                LogInfo($"Активности распределены по {activitiesByNamespace.Count} категориям (namespace)");

                int addedCount = 0;
                int errorCount = 0;

                foreach (var namespaceGroup in activitiesByNamespace)
                {
                    var namespaceName = namespaceGroup.Key;
                    var activitiesInNamespace = namespaceGroup.ToList();
                    
                    LogInfo($"Обработка категории '{namespaceName}': {activitiesInNamespace.Count} активностей");
                    
                    // Ищем или создаём категорию для namespace
                    var category = FindOrCreateCategory(namespaceName);
                    
                    // Очищаем категорию перед добавлением новых активностей
                    category.Tools.Clear();
                    
                    // Добавляем активности в категорию
                    foreach (var activity in activitiesInNamespace.OrderBy(a => a.Name))
                    {
                        try
                        {
                            // Загружаем сборку активности в текущий AppDomain если необходимо
                            EnsureAssemblyLoadedInCurrentAppDomain(activity);
                            var displayName = GetActivityDisplayName(activity);
                            var item = new ToolboxItemWrapper(activity, displayName);
                            category.Add(item);
                            addedCount++;
                            
                            LogInfo($"  ✓ Добавлена: '{displayName}'");
                        }
                        catch (Exception ex)
                        {
                            errorCount++;
                            LogError($"  ✗ Не удалось добавить: '{activity.Name}' - {ex.Message}");
                        }
                    }
                }

                LogInfo($"=== ИТОГ: Добавлено активностей: {addedCount}, пропущено (ошибки загрузки сборок): {errorCount} ===");
                
                if (errorCount > 0)
                {
                    LogInfo($"ПРИМЕЧАНИЕ: Активности с ошибками принадлежат сборкам, которые не загружены в текущий AppDomain.");
                    LogInfo($"Это нормальное поведение для внешних сборок. Активности были найдены при сканировании,");
                    LogInfo($"но не могут быть добавлены в тулбокс из-за ограничений .NET AppDomain.");
                }
            }
            catch (Exception ex)
            {
                LogError($"Ошибка обновления пользовательских активностей: {ex.Message}");
            }
        }

        /// <summary>
        /// Найти или создать категорию по имени
        /// </summary>
        private ToolboxCategory FindOrCreateCategory(string categoryName)
        {
            // Ищем существующую категорию
            var existingCategory = _toolboxControl.Categories
                .FirstOrDefault(c => c.CategoryName == categoryName);

            if (existingCategory != null)
            {
                return existingCategory;
            }

            // Создаём новую категорию
            var newCategory = new ToolboxCategory(categoryName);
            _toolboxControl.Categories.Add(newCategory);
            
            LogInfo($"Создана новая категория: {categoryName}");
            
            return newCategory;
        }

        /// <summary>
        /// Очистить пользовательские активности
        /// </summary>
        private void ClearCustomActivities()
        {
            _customCategory.Tools.Clear();
        }

        /// <summary>
        /// Получить отображаемое имя активности
        /// </summary>
        private string GetActivityDisplayName(Type activityType)
        {
            // Используем простое имя класса, убирая "Activity" в конце если есть
            var name = activityType.Name;
            if (name.EndsWith("Activity") && name.Length > 8)
            {
                name = name.Substring(0, name.Length - 8);
            }
            return name;
        }

        /// <summary>
        /// Показать тулбокс
        /// </summary>
        private void ShowToolbox()
        {
            ToolboxContainer.Visibility = Visibility.Visible;
            LoadingPanel.Visibility = Visibility.Collapsed;
            NoActivitiesPanel.Visibility = Visibility.Collapsed;
        }

        /// <summary>
        /// Показать панель загрузки
        /// </summary>
        private void ShowLoadingPanel()
        {
            LoadingPanel.Visibility = Visibility.Visible;
            ToolboxContainer.Visibility = Visibility.Collapsed;
            NoActivitiesPanel.Visibility = Visibility.Collapsed;
        }

        /// <summary>
        /// Скрыть панель загрузки
        /// </summary>
        private void HideLoadingPanel()
        {
            LoadingPanel.Visibility = Visibility.Collapsed;
            
            // Показываем тулбокс или панель "нет активностей"
            if (_systemCategory.Tools.Count > 0 || _customCategory.Tools.Count > 0)
            {
                ShowToolbox();
            }
            else
            {
                ShowNoActivitiesPanel();
            }
        }

        /// <summary>
        /// Показать панель "Нет активностей"
        /// </summary>
        private void ShowNoActivitiesPanel()
        {
            NoActivitiesPanel.Visibility = Visibility.Visible;
            ToolboxContainer.Visibility = Visibility.Collapsed;
            LoadingPanel.Visibility = Visibility.Collapsed;
        }

        /// <summary>
        /// Показать предупреждение
        /// </summary>
        private void ShowWarning(string message)
        {
            WarningText.Text = message;
            WarningPanel.Visibility = Visibility.Visible;
        }

        /// <summary>
        /// Скрыть предупреждение
        /// </summary>
        private void HideWarning()
        {
            WarningPanel.Visibility = Visibility.Collapsed;
        }

        /// <summary>
        /// Показать ошибку
        /// </summary>
        private void ShowError(string message)
        {
            ShowWarning($"❌ {message}");
        }

        #endregion

        #region Логирование

        private void LogInfo(string message)
        {
            System.Diagnostics.Debug.WriteLine($"[ToolboxVSIX.UI] INFO: {message}");
        }

        private void LogError(string message)
        {
            System.Diagnostics.Debug.WriteLine($"[ToolboxVSIX.UI] ERROR: {message}");
        }

        #endregion

        #region Вспомогательные методы для работы с сборками

        /// <summary>
        /// Убедиться что сборка типа загружена в текущий AppDomain
        /// </summary>
        private void EnsureAssemblyLoadedInCurrentAppDomain(Type type)
        {
            try
            {
                var assembly = type.Assembly;
                var assemblyLocation = assembly.Location;
                
                if (string.IsNullOrEmpty(assemblyLocation) || !File.Exists(assemblyLocation))
                {
                    LogInfo($"Путь к сборке не найден: {type.Assembly.FullName}");
                    return;
                }

                // Проверяем, загружена ли сборка в текущем AppDomain
                var assemblyName = assembly.GetName();
                var loadedAssembly = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => AssemblyNamesMatch(a.GetName(), assemblyName));

                if (loadedAssembly == null)
                {
                    // Загружаем сборку в текущий AppDomain
                    var loaded = System.Reflection.Assembly.LoadFrom(assemblyLocation);
                    LogInfo($"Загружена сборка в текущий AppDomain: {assemblyName.Name} из {assemblyLocation}");
                }
            }
            catch (Exception ex)
            {
                LogError($"Ошибка при загрузке сборки для типа {type.FullName}: {ex.Message}");
                throw; // Пробрасываем исключение, чтобы активность была помечена как ошибочная
            }
        }

        /// <summary>
        /// Сравнить имена сборок
        /// </summary>
        private bool AssemblyNamesMatch(System.Reflection.AssemblyName name1, System.Reflection.AssemblyName name2)
        {
            return name1.Name == name2.Name &&
                   name1.Version == name2.Version &&
                   name1.CultureInfo?.Name == name2.CultureInfo?.Name &&
                   ComparePublicKeyTokens(name1.GetPublicKeyToken(), name2.GetPublicKeyToken());
        }

        /// <summary>
        /// Сравнить токены публичных ключей
        /// </summary>
        private bool ComparePublicKeyTokens(byte[] token1, byte[] token2)
        {
            if (token1 == null && token2 == null) return true;
            if (token1 == null || token2 == null) return false;
            if (token1.Length != token2.Length) return false;
            
            for (int i = 0; i < token1.Length; i++)
            {
                if (token1[i] != token2[i]) return false;
            }
            
            return true;
        }

        #endregion

        #region Очистка ресурсов

        /// <summary>
        /// Отписка от событий при закрытии
        /// </summary>
        public void Cleanup()
        {
            try
            {
                if (_scanningService != null)
                {
                    _scanningService.ScanCompleted -= OnScanCompleted;
                    _scanningService.MissingAssembliesDetected -= OnMissingAssembliesDetected;
                }

                if (_documentTrackingService != null)
                {
                    _documentTrackingService.WorkflowDocumentOpened -= OnWorkflowDocumentOpened;
                    _documentTrackingService.DocumentChanged -= OnDocumentChanged;
                }
            }
            catch (Exception ex)
            {
                LogError($"Ошибка при очистке ресурсов: {ex.Message}");
            }
        }

        #endregion
    }
}