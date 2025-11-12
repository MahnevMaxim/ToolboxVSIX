using System;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;

namespace ToolboxVSIX.Services
{
    /// <summary>
    /// Сервис для обработки событий сборки проекта
    /// </summary>
    public class BuildEventService : IVsUpdateSolutionEvents2, IDisposable
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly IDocumentTrackingService _documentTrackingService;
        private readonly IActivityScanningService _scanningService;
        private IVsSolutionBuildManager2 _buildManager;
        private uint _buildEventsCookie;
        private bool _isListening;

        public BuildEventService(
            IServiceProvider serviceProvider,
            IDocumentTrackingService documentTrackingService,
            IActivityScanningService scanningService)
        {
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
            _documentTrackingService = documentTrackingService ?? throw new ArgumentNullException(nameof(documentTrackingService));
            _scanningService = scanningService ?? throw new ArgumentNullException(nameof(scanningService));
        }

        #region События

        /// <summary>
        /// Событие начала сборки проекта
        /// </summary>
        public event EventHandler<BuildStartedEventArgs> BuildStarted;

        /// <summary>
        /// Событие завершения сборки проекта
        /// </summary>
        public event EventHandler<BuildCompletedEventArgs> BuildCompleted;

        #endregion

        #region Публичные методы

        /// <summary>
        /// Начать прослушивание событий сборки
        /// </summary>
        public void StartListening()
        {
            if (_isListening)
                return;

            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                _buildManager = _serviceProvider.GetService(typeof(SVsSolutionBuildManager)) as IVsSolutionBuildManager2;
                if (_buildManager != null)
                {
                    var hr = _buildManager.AdviseUpdateSolutionEvents(this, out _buildEventsCookie);
                    if (ErrorHandler.Succeeded(hr))
                    {
                        _isListening = true;
                        LogInfo("Подписка на события сборки успешно выполнена");
                    }
                    else
                    {
                        LogError($"Ошибка подписки на события сборки. HRESULT: {hr}");
                    }
                }
                else
                {
                    LogError("Не удалось получить IVsSolutionBuildManager2");
                }
            }
            catch (Exception ex)
            {
                LogError($"Исключение при подписке на события сборки: {ex.Message}");
            }
        }

        /// <summary>
        /// Остановить прослушивание событий сборки
        /// </summary>
        public void StopListening()
        {
            if (!_isListening)
                return;

            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                if (_buildManager != null && _buildEventsCookie != 0)
                {
                    _buildManager.UnadviseUpdateSolutionEvents(_buildEventsCookie);
                    _buildEventsCookie = 0;
                }
                _isListening = false;
                LogInfo("Отписка от событий сборки выполнена");
            }
            catch (Exception ex)
            {
                LogError($"Ошибка при отписке от событий сборки: {ex.Message}");
            }
        }

        #endregion

        #region IVsUpdateSolutionEvents2 Implementation

        public int UpdateSolution_Begin(ref int pfCancelUpdate)
        {
            try
            {
                OnBuildStarted(new BuildStartedEventArgs());
                LogInfo("Начало сборки решения");
            }
            catch (Exception ex)
            {
                LogError($"Ошибка в UpdateSolution_Begin: {ex.Message}");
            }

            return VSConstants.S_OK;
        }

        public int UpdateSolution_Done(int fSucceeded, int fModified, int fCancelCommand)
        {
            try
            {
                var buildSucceeded = fSucceeded != 0;
                var buildModified = fModified != 0;
                var buildCancelled = fCancelCommand != 0;

                LogInfo($"Сборка завершена. Успех: {buildSucceeded}, Изменен: {buildModified}, Отменен: {buildCancelled}");

                var eventArgs = new BuildCompletedEventArgs
                {
                    Success = buildSucceeded,
                    Modified = buildModified,
                    Cancelled = buildCancelled
                };

                OnBuildCompleted(eventArgs);

                // Если сборка успешна и открыт XAML документ активности, запускаем сканирование
                if (buildSucceeded && !buildCancelled)
                {
                    ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
                    {
                        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();

                        if (_documentTrackingService.IsWorkflowDocument(_documentTrackingService.CurrentDocument))
                        {
                            LogInfo("Запуск сканирования после успешной сборки");
                            
                            try
                            {
                                await _scanningService.ScanProjectAsync(
                                    _documentTrackingService.CurrentProjectPath,
                                    forceRescan: false);
                            }
                            catch (Exception ex)
                            {
                                LogError($"Ошибка автоматического сканирования после сборки: {ex.Message}");
                            }
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                LogError($"Ошибка в UpdateSolution_Done: {ex.Message}");
            }

            return VSConstants.S_OK;
        }

        public int UpdateSolution_StartUpdate(ref int pfCancelUpdate)
        {
            return VSConstants.S_OK;
        }

        public int UpdateSolution_Cancel()
        {
            try
            {
                LogInfo("Сборка отменена");
                OnBuildCompleted(new BuildCompletedEventArgs { Cancelled = true });
            }
            catch (Exception ex)
            {
                LogError($"Ошибка в UpdateSolution_Cancel: {ex.Message}");
            }

            return VSConstants.S_OK;
        }

        public int OnActiveProjectCfgChange(IVsHierarchy pIVsHierarchy)
        {
            return VSConstants.S_OK;
        }

        public int UpdateProjectCfg_Begin(IVsHierarchy pHierProj, IVsCfg pCfgProj, IVsCfg pCfgSln, uint dwAction, ref int pfCancel)
        {
            return VSConstants.S_OK;
        }

        public int UpdateProjectCfg_Done(IVsHierarchy pHierProj, IVsCfg pCfgProj, IVsCfg pCfgSln, uint dwAction, int fSuccess, int fCancel)
        {
            try
            {
                if (fSuccess != 0 && fCancel == 0 && dwAction == (uint)VSSOLNBUILDUPDATEFLAGS.SBF_OPERATION_BUILD)
                {
                    // Получаем информацию о проекте
                    if (pHierProj != null)
                    {
                        ThreadHelper.ThrowIfNotOnUIThread();
                        
                        // Получаем путь к проекту
                        pHierProj.GetProperty(VSConstants.VSITEMID_ROOT, (int)__VSHPROPID.VSHPROPID_ProjectDir, out object projectDir);
                        pHierProj.GetProperty(VSConstants.VSITEMID_ROOT, (int)__VSHPROPID.VSHPROPID_ProjectName, out object projectName);

                        if (projectDir != null && projectName != null)
                        {
                            var projectPath = System.IO.Path.Combine(projectDir.ToString(), $"{projectName}.csproj");
                            
                            // Проверяем, является ли текущий открытый документ частью этого проекта
                            if (_documentTrackingService.CurrentProjectPath?.Equals(projectPath, StringComparison.OrdinalIgnoreCase) == true &&
                                _documentTrackingService.IsWorkflowDocument(_documentTrackingService.CurrentDocument))
                            {
                                LogInfo($"Проект {projectName} успешно собран, запуск сканирования");

                                ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
                                {
                                    try
                                    {
                                        await _scanningService.ScanProjectAsync(projectPath, forceRescan: false);
                                    }
                                    catch (Exception ex)
                                    {
                                        LogError($"Ошибка сканирования после сборки проекта {projectName}: {ex.Message}");
                                    }
                                });
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LogError($"Ошибка в UpdateProjectCfg_Done: {ex.Message}");
            }

            return VSConstants.S_OK;
        }

        #endregion

        #region Вспомогательные методы

        /// <summary>
        /// Логирование информации
        /// </summary>
        private void LogInfo(string message)
        {
            System.Diagnostics.Debug.WriteLine($"[ToolboxVSIX.BuildEvents] INFO: {message}");
        }

        /// <summary>
        /// Логирование ошибок
        /// </summary>
        private void LogError(string message)
        {
            System.Diagnostics.Debug.WriteLine($"[ToolboxVSIX.BuildEvents] ERROR: {message}");
        }

        private void OnBuildStarted(BuildStartedEventArgs e)
        {
            BuildStarted?.Invoke(this, e);
        }

        private void OnBuildCompleted(BuildCompletedEventArgs e)
        {
            BuildCompleted?.Invoke(this, e);
        }

        #endregion

        #region IDisposable

        public void Dispose()
        {
            StopListening();
        }

        #endregion
    }

    /// <summary>
    /// Аргументы события начала сборки
    /// </summary>
    public class BuildStartedEventArgs : EventArgs
    {
        public DateTime StartTime { get; set; } = DateTime.Now;
    }

    /// <summary>
    /// Аргументы события завершения сборки
    /// </summary>
    public class BuildCompletedEventArgs : EventArgs
    {
        public bool Success { get; set; }
        public bool Modified { get; set; }
        public bool Cancelled { get; set; }
        public DateTime CompletedTime { get; set; } = DateTime.Now;
    }
}