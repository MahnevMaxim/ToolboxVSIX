using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace ToolboxVSIX.Services
{
    /// <summary>
    /// Сервис кэширования проектов и их активностей
    /// </summary>
    public class ProjectCacheService : IProjectCacheService
    {
        private readonly Dictionary<string, Dictionary<string, List<Type>>> _projectCache;
        private readonly ReaderWriterLockSlim _lock;

        public ProjectCacheService()
        {
            _projectCache = new Dictionary<string, Dictionary<string, List<Type>>>();
            _lock = new ReaderWriterLockSlim();
        }

        /// <summary>
        /// Кэш проектов: ID проекта -> (Имя_сборки:Версия -> Список типов активностей)
        /// </summary>
        public Dictionary<string, Dictionary<string, List<Type>>> ProjectCache
        {
            get
            {
                _lock.EnterReadLock();
                try
                {
                    // Возвращаем глубокую копию для thread-safety
                    var copy = new Dictionary<string, Dictionary<string, List<Type>>>();
                    foreach (var project in _projectCache)
                    {
                        copy[project.Key] = new Dictionary<string, List<Type>>(project.Value);
                    }
                    return copy;
                }
                finally
                {
                    _lock.ExitReadLock();
                }
            }
        }

        /// <summary>
        /// Добавить активности в кэш проекта
        /// </summary>
        /// <param name="projectId">Идентификатор проекта</param>
        /// <param name="assemblyKey">Ключ сборки в формате "ИмяСборки:ВерсияФайла"</param>
        /// <param name="activities">Список типов активностей</param>
        public void AddActivitiesToProject(string projectId, string assemblyKey, List<Type> activities)
        {
            if (string.IsNullOrEmpty(projectId))
                throw new ArgumentException("ID проекта не может быть пустым", nameof(projectId));

            if (string.IsNullOrEmpty(assemblyKey))
                throw new ArgumentException("Ключ сборки не может быть пустым", nameof(assemblyKey));

            _lock.EnterWriteLock();
            try
            {
                if (!_projectCache.ContainsKey(projectId))
                {
                    _projectCache[projectId] = new Dictionary<string, List<Type>>();
                }

                _projectCache[projectId][assemblyKey] = new List<Type>(activities ?? new List<Type>());
            }
            finally
            {
                _lock.ExitWriteLock();
            }
        }

        /// <summary>
        /// Очистить кэш проекта
        /// </summary>
        /// <param name="projectId">Идентификатор проекта</param>
        public void ClearProjectCache(string projectId)
        {
            if (string.IsNullOrEmpty(projectId))
                return;

            _lock.EnterWriteLock();
            try
            {
                if (_projectCache.ContainsKey(projectId))
                {
                    _projectCache[projectId].Clear();
                    _projectCache.Remove(projectId);
                }
            }
            finally
            {
                _lock.ExitWriteLock();
            }
        }

        /// <summary>
        /// Получить все активности проекта
        /// </summary>
        /// <param name="projectId">Идентификатор проекта</param>
        /// <returns>Список всех активностей проекта</returns>
        public List<Type> GetProjectActivities(string projectId)
        {
            if (string.IsNullOrEmpty(projectId))
                return new List<Type>();

            _lock.EnterReadLock();
            try
            {
                if (!_projectCache.ContainsKey(projectId))
                    return new List<Type>();

                var allActivities = new List<Type>();
                foreach (var assembly in _projectCache[projectId])
                {
                    allActivities.AddRange(assembly.Value);
                }

                return allActivities.Distinct().ToList();
            }
            finally
            {
                _lock.ExitReadLock();
            }
        }

        /// <summary>
        /// Проверить наличие проекта в кэше
        /// </summary>
        /// <param name="projectId">Идентификатор проекта</param>
        /// <returns>True, если проект есть в кэше</returns>
        public bool HasProject(string projectId)
        {
            if (string.IsNullOrEmpty(projectId))
                return false;

            _lock.EnterReadLock();
            try
            {
                return _projectCache.ContainsKey(projectId) && _projectCache[projectId].Count > 0;
            }
            finally
            {
                _lock.ExitReadLock();
            }
        }

        /// <summary>
        /// Проверить наличие сборки в кэше проекта
        /// </summary>
        /// <param name="projectId">Идентификатор проекта</param>
        /// <param name="assemblyKey">Ключ сборки</param>
        /// <returns>True, если сборка есть в кэше</returns>
        public bool HasAssembly(string projectId, string assemblyKey)
        {
            if (string.IsNullOrEmpty(projectId) || string.IsNullOrEmpty(assemblyKey))
                return false;

            _lock.EnterReadLock();
            try
            {
                return _projectCache.ContainsKey(projectId) && 
                       _projectCache[projectId].ContainsKey(assemblyKey);
            }
            finally
            {
                _lock.ExitReadLock();
            }
        }

        /// <summary>
        /// Получить все проекты в кэше
        /// </summary>
        /// <returns>Список идентификаторов проектов</returns>
        public List<string> GetCachedProjects()
        {
            _lock.EnterReadLock();
            try
            {
                return _projectCache.Keys.ToList();
            }
            finally
            {
                _lock.ExitReadLock();
            }
        }

        /// <summary>
        /// Освободить ресурсы
        /// </summary>
        public void Dispose()
        {
            _lock?.Dispose();
        }
    }
}