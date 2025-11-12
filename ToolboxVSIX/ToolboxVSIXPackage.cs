using System;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using ToolboxVSIX.Commands;
using ToolboxVSIX.Services;
using ToolboxVSIX.ToolWindows;
using Task = System.Threading.Tasks.Task;

namespace ToolboxVSIX
{
    /// <summary>
    /// Главный пакет расширения ToolboxVSIX для работы с активностями Workflow Foundation
    /// </summary>
    /// <remarks>
    /// Этот пакет регистрирует все необходимые сервисы, окна инструментов и команды
    /// для работы с активностями WF в Visual Studio.
    /// </remarks>
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [ProvideToolWindow(typeof(WorkflowToolWindow), Style = VsDockStyle.Tabbed, Window = "B1E99781-AB81-11D0-B683-00AA00A3EE26", Orientation = ToolWindowOrientation.Left)]
    [ProvideMenuResource("Menus.ctmenu", 1)]
    [ProvideAutoLoad(VSConstants.UICONTEXT.SolutionExists_string, PackageAutoLoadFlags.BackgroundLoad)]
    [Guid(ToolboxVSIXPackage.PackageGuidString)]
    public sealed class ToolboxVSIXPackage : AsyncPackage
    {
        /// <summary>
        /// GUID пакета ToolboxVSIX
        /// </summary>
        public const string PackageGuidString = "dc5536e2-6a5f-42fc-a537-ccef27391f21";

        // Сервисы расширения
        private IProjectCacheService _cacheService;
        private IActivityScanningService _scanningService;
        private IDocumentTrackingService _documentTrackingService;
        private BuildEventService _buildEventService;

        /// <summary>
        /// Получить сервис кеша проектов
        /// </summary>
        public IProjectCacheService CacheService => _cacheService;
        
        /// <summary>
        /// Получить сервис сканирования активностей
        /// </summary>
        public IActivityScanningService ScanningService => _scanningService;
        
        /// <summary>
        /// Получить сервис отслеживания документов
        /// </summary>
        public IDocumentTrackingService DocumentTrackingService => _documentTrackingService;

        #region Package Members

        /// <summary>
        /// Инициализация пакета и всех его компонентов
        /// </summary>
        /// <param name="cancellationToken">Токен отмены для контроля инициализации</param>
        /// <param name="progress">Провайдер прогресса инициализации</param>
        /// <returns>Задача представляющая асинхронную инициализацию</returns>
        protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            try
            {
                // Переключаемся на главный поток для инициализации UI компонентов
                await this.JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);

                LogInfo("Начало инициализации ToolboxVSIX");

                // Этап 1: Регистрация сервисов
                await RegisterServicesAsync(cancellationToken, progress);

                // Этап 2: Инициализация команд
                await InitializeCommandsAsync(cancellationToken, progress);

                // Этап 3: Запуск сервисов
                await StartServicesAsync(cancellationToken, progress);

                LogInfo("Инициализация ToolboxVSIX завершена успешно");
            }
            catch (Exception ex)
            {
                LogError($"Критическая ошибка инициализации ToolboxVSIX: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// Регистрация и создание сервисов
        /// </summary>
        private async Task RegisterServicesAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            progress?.Report(new ServiceProgressData("Регистрация сервисов ToolboxVSIX..."));

            try
            {
                // Создаем сервис кэширования
                _cacheService = new ProjectCacheService();
                this.AddService(typeof(IProjectCacheService), async (container, ct, type) => _cacheService);

                // Создаем сервис сканирования активностей
                _scanningService = new ActivityScanningService(_cacheService, this);
                this.AddService(typeof(IActivityScanningService), async (container, ct, type) => _scanningService);

                // Создаем сервис отслеживания документов
                _documentTrackingService = new DocumentTrackingService(this);
                this.AddService(typeof(IDocumentTrackingService), async (container, ct, type) => _documentTrackingService);

                // Создаем сервис событий сборки
                _buildEventService = new BuildEventService(this, _documentTrackingService, _scanningService);

                LogInfo("Все сервисы успешно зарегистрированы");
            }
            catch (Exception ex)
            {
                LogError($"Ошибка регистрации сервисов: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// Инициализация команд расширения
        /// </summary>
        private async Task InitializeCommandsAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            progress?.Report(new ServiceProgressData("Инициализация команд ToolboxVSIX..."));

            try
            {
                // Инициализируем команду показа окна инструментов
                await ShowToolWindowCommand.InitializeAsync(this);

                LogInfo("Команды успешно инициализированы");
            }
            catch (Exception ex)
            {
                LogError($"Ошибка инициализации команд: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// Запуск фоновых сервисов
        /// </summary>
        private async Task StartServicesAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            progress?.Report(new ServiceProgressData("Запуск сервисов отслеживания..."));

            try
            {
                // Запускаем отслеживание документов
                _documentTrackingService?.StartTracking();

                // Запускаем отслеживание событий сборки
                _buildEventService?.StartListening();

                // Подписываемся на события для интеграции сервисов
                SubscribeToServiceEvents();

                LogInfo("Все сервисы запущены");
            }
            catch (Exception ex)
            {
                LogError($"Ошибка запуска сервисов: {ex.Message}");
                // Не пробрасываем исключение, так как основная функциональность может работать
            }
        }

        /// <summary>
        /// Подписка на события сервисов для интеграции
        /// </summary>
        private void SubscribeToServiceEvents()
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
                }

                if (_buildEventService != null)
                {
                    _buildEventService.BuildCompleted += OnBuildCompleted;
                }

                LogInfo("Подписка на события сервисов выполнена");
            }
            catch (Exception ex)
            {
                LogError($"Ошибка подписки на события: {ex.Message}");
            }
        }

        #endregion

        #region Обработчики событий сервисов

        /// <summary>
        /// Обработчик завершения сканирования
        /// </summary>
        private void OnScanCompleted(object sender, ScanCompletedEventArgs e)
        {
            ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
            {
                await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();

                if (e.Success)
                {
                    LogInfo($"Сканирование проекта завершено. Найдено активностей: {e.DiscoveredActivities?.Count ?? 0}");
                    
                    if (e.DiscoveredActivities != null && e.DiscoveredActivities.Count > 0)
                    {
                        LogInfo($"=== DIAGNOSTIC: Discovered Activities Details ===");
                        foreach (var activityType in e.DiscoveredActivities)
                        {
                            LogInfo($"  - Type: {activityType.FullName}");
                            LogInfo($"    Namespace: {activityType.Namespace}");
                            LogInfo($"    Assembly: {activityType.Assembly.GetName().Name}");
                            LogInfo($"    IsPublic: {activityType.IsPublic}");
                            LogInfo($"    IsAbstract: {activityType.IsAbstract}");
                        }
                        LogInfo($"=== End of Diagnostic Info ===");
                    }
                }
                else
                {
                    LogError($"Ошибка сканирования проекта: {e.Error?.Message}");
                }
            });
        }

        /// <summary>
        /// Обработчик обнаружения отсутствующих сборок
        /// </summary>
        private void OnMissingAssembliesDetected(object sender, MissingAssembliesEventArgs e)
        {
            LogInfo($"Обнаружены отсутствующие сборки в проекте {e.ProjectId}: {string.Join(", ", e.MissingAssemblies)}");
        }

        /// <summary>
        /// Обработчик открытия XAML документа активности
        /// </summary>
        private void OnWorkflowDocumentOpened(object sender, WorkflowDocumentEventArgs e)
        {
            LogInfo($"Открыт XAML документ активности: {e.DocumentPath}");
        }

        /// <summary>
        /// Обработчик завершения сборки
        /// </summary>
        private void OnBuildCompleted(object sender, BuildCompletedEventArgs e)
        {
            if (e.Success && !e.Cancelled)
            {
                LogInfo("Сборка завершена успешно");
            }
            else if (e.Cancelled)
            {
                LogInfo("Сборка была отменена");
            }
            else
            {
                LogInfo("Сборка завершена с ошибками");
            }
        }

        #endregion

        #region Логирование

        /// <summary>
        /// Логирование информационных сообщений
        /// </summary>
        private void LogInfo(string message)
        {
            System.Diagnostics.Debug.WriteLine($"[ToolboxVSIX.Package] INFO: {message}");
        }

        /// <summary>
        /// Логирование ошибок
        /// </summary>
        private void LogError(string message)
        {
            System.Diagnostics.Debug.WriteLine($"[ToolboxVSIX.Package] ERROR: {message}");
        }

        #endregion

        #region Очистка ресурсов

        /// <summary>
        /// Освобождение ресурсов при закрытии пакета
        /// </summary>
        /// <param name="disposing">True, если вызывается из Dispose</param>
        protected override void Dispose(bool disposing)
        {
            try
            {
                if (disposing)
                {
                    // Останавливаем сервисы
                    _documentTrackingService?.StopTracking();
                    _buildEventService?.StopListening();

                    // Освобождаем ресурсы сервисов
                    (_cacheService as IDisposable)?.Dispose();
                    _documentTrackingService?.Dispose();
                    _buildEventService?.Dispose();

                    LogInfo("Ресурсы ToolboxVSIX освобождены");
                }
            }
            catch (Exception ex)
            {
                LogError($"Ошибка при освобождении ресурсов: {ex.Message}");
            }
            finally
            {
                base.Dispose(disposing);
            }
        }

        #endregion
    }
}
