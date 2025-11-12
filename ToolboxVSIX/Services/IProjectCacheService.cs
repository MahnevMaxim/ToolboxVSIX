using System;
using System.Collections.Generic;

namespace ToolboxVSIX.Services
{
    /// <summary>
    /// Интерфейс для сервиса кэширования проектов и их активностей
    /// </summary>
    public interface IProjectCacheService
    {
        /// <summary>
        /// Кэш проектов: ID проекта -> (Имя_сборки:Версия -> Список типов активностей)
        /// </summary>
        Dictionary<string, Dictionary<string, List<Type>>> ProjectCache { get; }

        /// <summary>
        /// Добавить активности в кэш проекта
        /// </summary>
        /// <param name="projectId">Идентификатор проекта</param>
        /// <param name="assemblyKey">Ключ сборки в формате "ИмяСборки:ВерсияФайла"</param>
        /// <param name="activities">Список типов активностей</param>
        void AddActivitiesToProject(string projectId, string assemblyKey, List<Type> activities);

        /// <summary>
        /// Очистить кэш проекта
        /// </summary>
        /// <param name="projectId">Идентификатор проекта</param>
        void ClearProjectCache(string projectId);

        /// <summary>
        /// Получить все активности проекта
        /// </summary>
        /// <param name="projectId">Идентификатор проекта</param>
        /// <returns>Список всех активностей проекта</returns>
        List<Type> GetProjectActivities(string projectId);

        /// <summary>
        /// Проверить наличие проекта в кэше
        /// </summary>
        /// <param name="projectId">Идентификатор проекта</param>
        /// <returns>True, если проект есть в кэше</returns>
        bool HasProject(string projectId);

        /// <summary>
        /// Проверить наличие сборки в кэше проекта
        /// </summary>
        /// <param name="projectId">Идентификатор проекта</param>
        /// <param name="assemblyKey">Ключ сборки</param>
        /// <returns>True, если сборка есть в кэше</returns>
        bool HasAssembly(string projectId, string assemblyKey);

        /// <summary>
        /// Получить все проекты в кэше
        /// </summary>
        /// <returns>Список идентификаторов проектов</returns>
        List<string> GetCachedProjects();
    }
}