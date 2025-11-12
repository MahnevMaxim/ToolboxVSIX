using System;

namespace ToolboxVSIX.Services
{
    /// <summary>
    /// Интерфейс для отслеживания документов Visual Studio
    /// </summary>
    public interface IDocumentTrackingService : IDisposable
    {
        /// <summary>
        /// Текущий активный документ
        /// </summary>
        string CurrentDocument { get; }

        /// <summary>
        /// Путь к проекту текущего документа
        /// </summary>
        string CurrentProjectPath { get; }

        /// <summary>
        /// ID проекта текущего документа
        /// </summary>
        string CurrentProjectId { get; }

        /// <summary>
        /// Проверить, является ли документ XAML активностью Workflow
        /// </summary>
        /// <param name="documentPath">Путь к документу</param>
        /// <returns>True, если это XAML активность</returns>
        bool IsWorkflowDocument(string documentPath);

        /// <summary>
        /// Получить путь к проекту по документу
        /// </summary>
        /// <param name="documentPath">Путь к документу</param>
        /// <returns>Путь к проекту</returns>
        string GetProjectPath(string documentPath);

        /// <summary>
        /// Получить ID проекта по документу
        /// </summary>
        /// <param name="documentPath">Путь к документу</param>
        /// <returns>ID проекта</returns>
        string GetProjectId(string documentPath);

        /// <summary>
        /// Начать отслеживание документов
        /// </summary>
        void StartTracking();

        /// <summary>
        /// Остановить отслеживание документов
        /// </summary>
        void StopTracking();

        /// <summary>
        /// Событие открытия XAML активности
        /// </summary>
        event EventHandler<WorkflowDocumentEventArgs> WorkflowDocumentOpened;

        /// <summary>
        /// Событие переключения документа
        /// </summary>
        event EventHandler<DocumentChangedEventArgs> DocumentChanged;

        /// <summary>
        /// Событие закрытия документа
        /// </summary>
        event EventHandler<DocumentClosedEventArgs> DocumentClosed;
    }

    /// <summary>
    /// Аргументы события документа Workflow
    /// </summary>
    public class WorkflowDocumentEventArgs : EventArgs
    {
        public string DocumentPath { get; set; }
        public string ProjectPath { get; set; }
        public string ProjectId { get; set; }
        public bool IsFirstTimeOpened { get; set; }
    }

    /// <summary>
    /// Аргументы события изменения документа
    /// </summary>
    public class DocumentChangedEventArgs : EventArgs
    {
        public string PreviousDocument { get; set; }
        public string CurrentDocument { get; set; }
        public string ProjectPath { get; set; }
        public string ProjectId { get; set; }
        public bool IsWorkflowDocument { get; set; }
    }

    /// <summary>
    /// Аргументы события закрытия документа
    /// </summary>
    public class DocumentClosedEventArgs : EventArgs
    {
        public string DocumentPath { get; set; }
        public string ProjectPath { get; set; }
        public string ProjectId { get; set; }
        public bool WasWorkflowDocument { get; set; }
    }
}