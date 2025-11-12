using System;
using System.IO;
using System.Xml.Linq;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;

namespace ToolboxVSIX.Services
{
    /// <summary>
    /// Сервис отслеживания документов Visual Studio
    /// </summary>
    public class DocumentTrackingService : IDocumentTrackingService, IVsRunningDocTableEvents
    {
        private readonly IServiceProvider _serviceProvider;
        private IVsRunningDocumentTable _runningDocumentTable;
        private uint _rdtCookie;
        private bool _isTracking;

        public DocumentTrackingService(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
        }

        #region События

        /// <summary>
        /// Событие открытия XAML активности
        /// </summary>
        public event EventHandler<WorkflowDocumentEventArgs> WorkflowDocumentOpened;

        /// <summary>
        /// Событие переключения документа
        /// </summary>
        public event EventHandler<DocumentChangedEventArgs> DocumentChanged;

        /// <summary>
        /// Событие закрытия документа
        /// </summary>
        public event EventHandler<DocumentClosedEventArgs> DocumentClosed;

        #endregion

        #region Свойства

        /// <summary>
        /// Текущий активный документ
        /// </summary>
        public string CurrentDocument { get; private set; }

        /// <summary>
        /// Путь к проекту текущего документа
        /// </summary>
        public string CurrentProjectPath { get; private set; }

        /// <summary>
        /// ID проекта текущего документа
        /// </summary>
        public string CurrentProjectId { get; private set; }

        #endregion

        #region Публичные методы

        /// <summary>
        /// Начать отслеживание документов
        /// </summary>
        public void StartTracking()
        {
            if (_isTracking)
                return;

            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                _runningDocumentTable = _serviceProvider.GetService(typeof(SVsRunningDocumentTable)) as IVsRunningDocumentTable;
                if (_runningDocumentTable != null)
                {
                    var hr = _runningDocumentTable.AdviseRunningDocTableEvents(this, out _rdtCookie);
                    if (ErrorHandler.Succeeded(hr))
                    {
                        _isTracking = true;
                        
                        // Проверяем текущий активный документ
                        UpdateCurrentDocument();
                    }
                }
            }
            catch (Exception ex)
            {
                LogError($"Ошибка при запуске отслеживания документов: {ex.Message}");
            }
        }

        /// <summary>
        /// Остановить отслеживание документов
        /// </summary>
        public void StopTracking()
        {
            if (!_isTracking)
                return;

            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                if (_runningDocumentTable != null && _rdtCookie != 0)
                {
                    _runningDocumentTable.UnadviseRunningDocTableEvents(_rdtCookie);
                    _rdtCookie = 0;
                }
                _isTracking = false;
            }
            catch (Exception ex)
            {
                LogError($"Ошибка при остановке отслеживания документов: {ex.Message}");
            }
        }

        /// <summary>
        /// Проверить, является ли документ XAML активностью Workflow
        /// </summary>
        /// <param name="documentPath">Путь к документу</param>
        /// <returns>True, если это XAML активность</returns>
        public bool IsWorkflowDocument(string documentPath)
        {
            try
            {
                if (string.IsNullOrEmpty(documentPath) || !File.Exists(documentPath))
                    return false;

                // Проверяем расширение файла
                if (!Path.GetExtension(documentPath).Equals(".xaml", StringComparison.OrdinalIgnoreCase))
                    return false;

                // Проверяем содержимое XAML
                var content = File.ReadAllText(documentPath);
                var doc = XDocument.Parse(content);
                var root = doc.Root;

                if (root == null)
                    return false;

                // Проверяем корневой элемент
                var rootName = root.Name.LocalName;
                return rootName == "Activity" || 
                       rootName.EndsWith("Activity") ||
                       (content.Contains("x:Class") && content.Contains("Activity")) ||
                       content.Contains("xmlns=\"http://schemas.microsoft.com/netfx/2009/xaml/activities\"");
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Получить путь к проекту по документу
        /// </summary>
        /// <param name="documentPath">Путь к документу</param>
        /// <returns>Путь к проекту</returns>
        public string GetProjectPath(string documentPath)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                if (string.IsNullOrEmpty(documentPath))
                    return null;

                var hierarchy = GetDocumentHierarchy(documentPath);
                if (hierarchy != null)
                {
                    hierarchy.GetProperty(VSConstants.VSITEMID_ROOT, (int)__VSHPROPID.VSHPROPID_ProjectDir, out object projectDir);
                    hierarchy.GetProperty(VSConstants.VSITEMID_ROOT, (int)__VSHPROPID.VSHPROPID_ProjectName, out object projectName);

                    if (projectDir != null && projectName != null)
                    {
                        var projectDirPath = projectDir.ToString();
                        var projectFileName = projectName.ToString();
                        
                        // Ищем файл проекта (.csproj, .vbproj, .fsproj)
                        var extensions = new[] { ".csproj", ".vbproj", ".fsproj" };
                        foreach (var ext in extensions)
                        {
                            var projectPath = Path.Combine(projectDirPath, Path.ChangeExtension(projectFileName, ext));
                            if (File.Exists(projectPath))
                                return projectPath;
                        }
                    }
                }

                // Fallback: поиск вверх по дереву каталогов
                var dir = Path.GetDirectoryName(documentPath);
                while (!string.IsNullOrEmpty(dir))
                {
                    var projectFiles = Directory.GetFiles(dir, "*.csproj");
                    if (projectFiles.Length > 0)
                        return projectFiles[0];

                    projectFiles = Directory.GetFiles(dir, "*.vbproj");
                    if (projectFiles.Length > 0)
                        return projectFiles[0];

                    projectFiles = Directory.GetFiles(dir, "*.fsproj");
                    if (projectFiles.Length > 0)
                        return projectFiles[0];

                    dir = Path.GetDirectoryName(dir);
                }

                return null;
            }
            catch (Exception ex)
            {
                LogError($"Ошибка при получении пути проекта для {documentPath}: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Получить ID проекта по документу
        /// </summary>
        /// <param name="documentPath">Путь к документу</param>
        /// <returns>ID проекта</returns>
        public string GetProjectId(string documentPath)
        {
            var projectPath = GetProjectPath(documentPath);
            return !string.IsNullOrEmpty(projectPath) ? 
                   Path.GetFullPath(projectPath).ToLowerInvariant() : 
                   null;
        }

        #endregion

        #region IVsRunningDocTableEvents Implementation

        public int OnAfterFirstDocumentLock(uint docCookie, uint dwRDTLockType, uint dwReadLocksRemaining, uint dwEditLocksRemaining)
        {
            return VSConstants.S_OK;
        }

        public int OnBeforeLastDocumentUnlock(uint docCookie, uint dwRDTLockType, uint dwReadLocksRemaining, uint dwEditLocksRemaining)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                var documentPath = GetDocumentPath(docCookie);
                if (IsWorkflowDocument(documentPath))
                {
                    var projectPath = GetProjectPath(documentPath);
                    var projectId = GetProjectId(documentPath);

                    OnDocumentClosed(new DocumentClosedEventArgs
                    {
                        DocumentPath = documentPath,
                        ProjectPath = projectPath,
                        ProjectId = projectId,
                        WasWorkflowDocument = true
                    });
                }
            }
            catch (Exception ex)
            {
                LogError($"Ошибка при обработке закрытия документа: {ex.Message}");
            }

            return VSConstants.S_OK;
        }

        public int OnAfterSave(uint docCookie)
        {
            return VSConstants.S_OK;
        }

        public int OnAfterAttributeChange(uint docCookie, uint grfAttribs)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                // Проверяем изменение активного документа
                if ((grfAttribs & (uint)__VSRDTATTRIB.RDTA_DocDataReloaded) != 0)
                {
                    UpdateCurrentDocument();
                }
            }
            catch (Exception ex)
            {
                LogError($"Ошибка при обработке изменения атрибутов документа: {ex.Message}");
            }

            return VSConstants.S_OK;
        }

        public int OnBeforeDocumentWindowShow(uint docCookie, int fFirstShow, IVsWindowFrame pFrame)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                var previousDocument = CurrentDocument;
                var documentPath = GetDocumentPath(docCookie);
                
                if (!string.IsNullOrEmpty(documentPath))
                {
                    UpdateCurrentDocumentInfo(documentPath);

                    // Вызываем событие изменения документа
                    OnDocumentChanged(new DocumentChangedEventArgs
                    {
                        PreviousDocument = previousDocument,
                        CurrentDocument = documentPath,
                        ProjectPath = CurrentProjectPath,
                        ProjectId = CurrentProjectId,
                        IsWorkflowDocument = IsWorkflowDocument(documentPath)
                    });

                    // Если это XAML активность и первое открытие
                    if (fFirstShow != 0 && IsWorkflowDocument(documentPath))
                    {
                        OnWorkflowDocumentOpened(new WorkflowDocumentEventArgs
                        {
                            DocumentPath = documentPath,
                            ProjectPath = CurrentProjectPath,
                            ProjectId = CurrentProjectId,
                            IsFirstTimeOpened = true
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                LogError($"Ошибка при обработке показа документа: {ex.Message}");
            }

            return VSConstants.S_OK;
        }

        public int OnAfterDocumentWindowHide(uint docCookie, IVsWindowFrame pFrame)
        {
            return VSConstants.S_OK;
        }

        #endregion

        #region Вспомогательные методы

        /// <summary>
        /// Получить путь к документу по cookie
        /// </summary>
        private string GetDocumentPath(uint docCookie)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                _runningDocumentTable.GetDocumentInfo(docCookie, out uint grfRDTFlags, out uint dwReadLocks, out uint dwEditLocks, 
                    out string pbstrMkDocument, out IVsHierarchy ppHier, out uint pitemid, out IntPtr ppunkDocData);
                
                return pbstrMkDocument;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Получить иерархию для документа
        /// </summary>
        private IVsHierarchy GetDocumentHierarchy(string documentPath)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                if (_runningDocumentTable.FindAndLockDocument((uint)_VSRDTFLAGS.RDT_NoLock, documentPath, 
                    out IVsHierarchy hierarchy, out uint itemid, out IntPtr docData, out uint docCookie) == VSConstants.S_OK)
                {
                    return hierarchy;
                }
            }
            catch
            {
                // Игнорируем ошибки
            }

            return null;
        }

        /// <summary>
        /// Обновить информацию о текущем документе
        /// </summary>
        private void UpdateCurrentDocument()
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                // Получаем активный документ из DTE
                var dte = _serviceProvider.GetService(typeof(EnvDTE.DTE)) as EnvDTE.DTE;
                if (dte?.ActiveDocument != null)
                {
                    UpdateCurrentDocumentInfo(dte.ActiveDocument.FullName);
                }
            }
            catch (Exception ex)
            {
                LogError($"Ошибка при обновлении текущего документа: {ex.Message}");
            }
        }

        /// <summary>
        /// Обновить информацию о текущем документе
        /// </summary>
        private void UpdateCurrentDocumentInfo(string documentPath)
        {
            CurrentDocument = documentPath;
            CurrentProjectPath = GetProjectPath(documentPath);
            CurrentProjectId = GetProjectId(documentPath);
        }

        /// <summary>
        /// Логирование ошибок
        /// </summary>
        private void LogError(string message)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"[ToolboxVSIX.DocumentTracking] {message}");
            }
            catch
            {
                // Игнорируем ошибки логирования
            }
        }

        private void OnWorkflowDocumentOpened(WorkflowDocumentEventArgs e)
        {
            WorkflowDocumentOpened?.Invoke(this, e);
        }

        private void OnDocumentChanged(DocumentChangedEventArgs e)
        {
            DocumentChanged?.Invoke(this, e);
        }

        private void OnDocumentClosed(DocumentClosedEventArgs e)
        {
            DocumentClosed?.Invoke(this, e);
        }

        #endregion

        #region IDisposable

        public void Dispose()
        {
            StopTracking();
        }

        #endregion
    }
}