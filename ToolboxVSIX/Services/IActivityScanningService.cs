using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ToolboxVSIX.Services
{
    /// <summary>
    /// Интерфейс для сервиса сканирования активностей
    /// </summary>
    public interface IActivityScanningService
    {
        /// <summary>
        /// Сканировать проект на активности
        /// </summary>
        /// <param name="projectPath">Путь к проекту</param>
        /// <param name="forceRescan">Принудительное пересканирование</param>
        /// <returns>Список найденных типов активностей</returns>
        Task<List<Type>> ScanProjectAsync(string projectPath, bool forceRescan = false);

        /// <summary>
        /// Проверить наличие XAML активностей в проекте
        /// </summary>
        /// <param name="projectPath">Путь к проекту</param>
        /// <returns>True, если проект содержит XAML активности</returns>
        bool HasXamlActivities(string projectPath);

        /// <summary>
        /// Получить список сборок активностей для проекта
        /// </summary>
        /// <param name="projectPath">Путь к проекту</param>
        /// <returns>Список путей к сборкам активностей</returns>
        List<string> GetActivityAssemblies(string projectPath);

        /// <summary>
        /// Проверить наличие сборки в папке Debug проекта
        /// </summary>
        /// <param name="projectPath">Путь к проекту</param>
        /// <param name="assemblyName">Имя сборки</param>
        /// <returns>True, если сборка найдена</returns>
        bool IsAssemblyBuilt(string projectPath, string assemblyName);

        /// <summary>
        /// Событие завершения сканирования
        /// </summary>
        event EventHandler<ScanCompletedEventArgs> ScanCompleted;

        /// <summary>
        /// Событие обнаружения отсутствующих сборок
        /// </summary>
        event EventHandler<MissingAssembliesEventArgs> MissingAssembliesDetected;
    }

    /// <summary>
    /// Аргументы события завершения сканирования
    /// </summary>
    public class ScanCompletedEventArgs : EventArgs
    {
        public string ProjectId { get; set; }
        public string ProjectPath { get; set; }
        public List<Type> DiscoveredActivities { get; set; }
        public List<string> ProcessedAssemblies { get; set; }
        public bool Success { get; set; }
        public Exception Error { get; set; }
        public TimeSpan ScanDuration { get; set; }
    }

    /// <summary>
    /// Аргументы события отсутствующих сборок
    /// </summary>
    public class MissingAssembliesEventArgs : EventArgs
    {
        public string ProjectId { get; set; }
        public string ProjectPath { get; set; }
        public List<string> MissingAssemblies { get; set; }
        public string Message => $"В проекте имеются новые ссылки, соберите проект";
    }
}