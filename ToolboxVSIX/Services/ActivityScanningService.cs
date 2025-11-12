using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Xml.Linq;
using Microsoft.VisualStudio.Shell;
using System.Activities;
using System.Diagnostics;

namespace ToolboxVSIX.Services
{
    /// <summary>
    /// Сервис сканирования активностей в проектах
    /// </summary>
    public class ActivityScanningService : IActivityScanningService
    {
        private readonly IProjectCacheService _cacheService;
        private readonly IServiceProvider _serviceProvider;

        public ActivityScanningService(IProjectCacheService cacheService, IServiceProvider serviceProvider)
        {
            _cacheService = cacheService ?? throw new ArgumentNullException(nameof(cacheService));
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
        }

        /// <summary>
        /// Событие завершения сканирования
        /// </summary>
        public event EventHandler<ScanCompletedEventArgs> ScanCompleted;

        /// <summary>
        /// Событие обнаружения отсутствующих сборок
        /// </summary>
        public event EventHandler<MissingAssembliesEventArgs> MissingAssembliesDetected;

        /// <summary>
        /// Асинхронное сканирование проекта
        /// </summary>
        /// <param name="projectPath">Путь к проекту</param>
        /// <param name="forceRescan">Принудительное пересканирование</param>
        /// <returns>Список найденных типов активностей</returns>
        public async Task<List<Type>> ScanProjectAsync(string projectPath, bool forceRescan = false)
        {
            var stopwatch = Stopwatch.StartNew();
            var discoveredActivities = new List<Type>();
            var processedAssemblies = new List<string>();
            Exception scanError = null;

            try
            {
                // Получаем ID проекта
                string projectId = GetProjectId(projectPath);
                if (string.IsNullOrEmpty(projectId))
                {
                    throw new InvalidOperationException($"Не удалось получить ID проекта: {projectPath}");
                }

                // Проверяем кэш, если не принудительное сканирование
                if (!forceRescan && _cacheService.HasProject(projectId))
                {
                    discoveredActivities = _cacheService.GetProjectActivities(projectId);
                    OnScanCompleted(new ScanCompletedEventArgs
                    {
                        ProjectId = projectId,
                        ProjectPath = projectPath,
                        DiscoveredActivities = discoveredActivities,
                        ProcessedAssemblies = new List<string>(),
                        Success = true,
                        ScanDuration = stopwatch.Elapsed
                    });
                    return discoveredActivities;
                }

                // Очищаем кэш при принудительном сканировании
                if (forceRescan)
                {
                    _cacheService.ClearProjectCache(projectId);
                }

                // Получаем список сборок активностей
                var activityAssemblies = GetActivityAssemblies(projectPath);
                var missingAssemblies = new List<string>();

                foreach (var assemblyName in activityAssemblies)
                {
                    try
                    {
                        // Проверяем наличие сборки в папке Debug
                        if (!IsAssemblyBuilt(projectPath, assemblyName))
                        {
                            missingAssemblies.Add(assemblyName);
                            continue;
                        }

                        var assemblyPath = GetAssemblyPath(projectPath, assemblyName);
                        var assemblyVersion = GetAssemblyVersion(assemblyPath);
                        var assemblyKey = $"{assemblyName}:{assemblyVersion}";

                        // Проверяем кэш для конкретной сборки
                        if (!forceRescan && _cacheService.HasAssembly(projectId, assemblyKey))
                        {
                            continue;
                        }

                        // Загружаем типы из сборки
                        var activities = await LoadActivitiesFromAssemblyAsync(assemblyPath);
                        
                        if (activities.Count > 0)
                        {
                            discoveredActivities.AddRange(activities);
                            _cacheService.AddActivitiesToProject(projectId, assemblyKey, activities);
                            processedAssemblies.Add(assemblyName);
                        }
                    }
                    catch (Exception ex)
                    {
                        // Логируем ошибку, но продолжаем сканирование
                        LogError($"Ошибка при сканировании сборки {assemblyName}: {ex.Message}");
                    }
                }

                // Уведомляем о отсутствующих сборках
                if (missingAssemblies.Count > 0)
                {
                    OnMissingAssembliesDetected(new MissingAssembliesEventArgs
                    {
                        ProjectId = projectId,
                        ProjectPath = projectPath,
                        MissingAssemblies = missingAssemblies
                    });
                }

                stopwatch.Stop();

                OnScanCompleted(new ScanCompletedEventArgs
                {
                    ProjectId = projectId,
                    ProjectPath = projectPath,
                    DiscoveredActivities = discoveredActivities,
                    ProcessedAssemblies = processedAssemblies,
                    Success = true,
                    ScanDuration = stopwatch.Elapsed
                });

                return discoveredActivities;
            }
            catch (Exception ex)
            {
                scanError = ex;
                stopwatch.Stop();

                OnScanCompleted(new ScanCompletedEventArgs
                {
                    ProjectId = GetProjectId(projectPath),
                    ProjectPath = projectPath,
                    DiscoveredActivities = discoveredActivities,
                    ProcessedAssemblies = processedAssemblies,
                    Success = false,
                    Error = ex,
                    ScanDuration = stopwatch.Elapsed
                });

                LogError($"Ошибка сканирования проекта {projectPath}: {ex.Message}");
                return discoveredActivities;
            }
        }

        /// <summary>
        /// Проверить наличие XAML активностей в проекте
        /// </summary>
        /// <param name="projectPath">Путь к проекту</param>
        /// <returns>True, если проект содержит XAML активности</returns>
        public bool HasXamlActivities(string projectPath)
        {
            try
            {
                if (!File.Exists(projectPath))
                    return false;

                var projectDir = Path.GetDirectoryName(projectPath);
                var xamlFiles = Directory.GetFiles(projectDir, "*.xaml", SearchOption.AllDirectories);

                foreach (var xamlFile in xamlFiles)
                {
                    if (IsWorkflowXaml(xamlFile))
                        return true;
                }

                return false;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Получить список сборок активностей для проекта
        /// </summary>
        /// <param name="projectPath">Путь к проекту</param>
        /// <returns>Список имен сборок активностей</returns>
        public List<string> GetActivityAssemblies(string projectPath)
        {
            var assemblies = new List<string>();

            try
            {
                if (!File.Exists(projectPath))
                    return assemblies;

                var projectContent = File.ReadAllText(projectPath);
                var doc = XDocument.Parse(projectContent);

                // Получаем namespace для правильного парсинга
                var ns = doc.Root?.GetDefaultNamespace() ?? XNamespace.None;

                LogInfo($"Анализ проекта: {projectPath}");
                LogInfo($"XML Namespace: {ns}");

                // Ищем Reference элементы с Activities в названии
                var references = doc.Descendants(ns + "Reference")
                    .Select(r => r.Attribute("Include")?.Value)
                    .Where(name => !string.IsNullOrEmpty(name) &&
                                  (name.StartsWith("Activities.") || name.Contains("Activity")))
                    .ToList();

                LogInfo($"Найдено References: {string.Join(", ", references)}");

                // Ищем ProjectReference элементы (для проектов в решении)
                var projectReferences = doc.Descendants(ns + "ProjectReference")
                    .Select(pr => pr.Attribute("Include")?.Value)
                    .Where(path => !string.IsNullOrEmpty(path))
                    .Select(path => Path.GetFileNameWithoutExtension(path))
                    .Where(name => name?.StartsWith("Activities.") == true || name?.Contains("Activity") == true)
                    .ToList();

                LogInfo($"Найдено ProjectReferences: {string.Join(", ", projectReferences)}");

                assemblies.AddRange(references);
                assemblies.AddRange(projectReferences);

                // Проверяем, содержит ли сам проект XAML активности
                var xamlActivities = doc.Descendants(ns + "XamlAppDef")
                    .Concat(doc.Descendants(ns + "Page"))
                    .Select(x => x.Attribute("Include")?.Value)
                    .Where(name => !string.IsNullOrEmpty(name) &&
                                  name.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                LogInfo($"Найдено XAML файлов: {string.Join(", ", xamlActivities)}");

                // Если проект содержит XAML активности, добавляем его собственную сборку
                if (xamlActivities.Any())
                {
                    var projectName = Path.GetFileNameWithoutExtension(projectPath);
                    assemblies.Add(projectName);
                    LogInfo($"Добавлена собственная сборка проекта: {projectName}");
                }

                var result = assemblies.Distinct().ToList();
                LogInfo($"Итоговый список сборок: {string.Join(", ", result)}");
                
                return result;
            }
            catch (Exception ex)
            {
                LogError($"Ошибка при анализе зависимостей проекта {projectPath}: {ex.Message}");
                return assemblies;
            }
        }

        /// <summary>
        /// Проверить наличие сборки в папке Debug проекта
        /// </summary>
        /// <param name="projectPath">Путь к проекту</param>
        /// <param name="assemblyName">Имя сборки</param>
        /// <returns>True, если сборка найдена</returns>
        public bool IsAssemblyBuilt(string projectPath, string assemblyName)
        {
            try
            {
                var assemblyPath = GetAssemblyPath(projectPath, assemblyName);
                return File.Exists(assemblyPath);
            }
            catch
            {
                return false;
            }
        }

        #region Вспомогательные методы

        /// <summary>
        /// Получить ID проекта
        /// </summary>
        private string GetProjectId(string projectPath)
        {
            try
            {
                // Используем путь к проекту как уникальный идентификатор
                return Path.GetFullPath(projectPath).ToLowerInvariant();
            }
            catch
            {
                return Guid.NewGuid().ToString();
            }
        }

        /// <summary>
        /// Получить путь к сборке в папке Debug
        /// </summary>
        private string GetAssemblyPath(string projectPath, string assemblyName)
        {
            var projectDir = Path.GetDirectoryName(projectPath);
            var debugDir = Path.Combine(projectDir, "bin", "Debug");
            
            // Убираем версию из имени, если она есть
            var cleanAssemblyName = assemblyName.Split(',')[0];
            
            return Path.Combine(debugDir, $"{cleanAssemblyName}.dll");
        }

        /// <summary>
        /// Получить версию сборки
        /// </summary>
        private string GetAssemblyVersion(string assemblyPath)
        {
            try
            {
                var fileInfo = new FileInfo(assemblyPath);
                return fileInfo.LastWriteTime.ToString("yyyyMMddHHmmss");
            }
            catch
            {
                return "unknown";
            }
        }

        /// <summary>
        /// Проверить, является ли XAML файл активностью Workflow
        /// </summary>
        private bool IsWorkflowXaml(string xamlPath)
        {
            try
            {
                var content = File.ReadAllText(xamlPath);
                var doc = XDocument.Parse(content);
                var root = doc.Root;

                // Проверяем корневой элемент на наличие Activity
                return root != null && 
                       (root.Name.LocalName == "Activity" || 
                        root.Name.LocalName.EndsWith("Activity") ||
                        content.Contains("x:Class") && content.Contains("Activity"));
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Загрузить активности из сборки
        /// </summary>
        private async Task<List<Type>> LoadActivitiesFromAssemblyAsync(string assemblyPath)
        {
            return await Task.Run(() =>
            {
                var activities = new List<Type>();

                try
                {
                    var assembly = Assembly.LoadFrom(assemblyPath);
                    var types = assembly.GetTypes();

                    foreach (var type in types)
                    {
                        if (IsActivityType(type))
                        {
                            activities.Add(type);
                        }
                    }
                }
                catch (Exception ex)
                {
                    LogError($"Ошибка загрузки типов из сборки {assemblyPath}: {ex.Message}");
                }

                return activities;
            });
        }

        /// <summary>
        /// Проверить, является ли тип активностью
        /// </summary>
        private bool IsActivityType(Type type)
        {
            try
            {
                return type.IsPublic && 
                       !type.IsAbstract && 
                       typeof(System.Activities.Activity).IsAssignableFrom(type);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Логирование информации
        /// </summary>
        private void LogInfo(string message)
        {
            try
            {
                // Логирование в Debug Output
                System.Diagnostics.Debug.WriteLine($"[ToolboxVSIX.Scanning] INFO: {message}");
            }
            catch
            {
                // Игнорируем ошибки логирования
            }
        }

        /// <summary>
        /// Логирование ошибок
        /// </summary>
        private void LogError(string message)
        {
            try
            {
                // Логирование в Debug Output
                System.Diagnostics.Debug.WriteLine($"[ToolboxVSIX.Scanning] ERROR: {message}");
            }
            catch
            {
                // Игнорируем ошибки логирования
            }
        }

        private void OnScanCompleted(ScanCompletedEventArgs e)
        {
            ScanCompleted?.Invoke(this, e);
        }

        private void OnMissingAssembliesDetected(MissingAssembliesEventArgs e)
        {
            MissingAssembliesDetected?.Invoke(this, e);
        }

        #endregion
    }
}