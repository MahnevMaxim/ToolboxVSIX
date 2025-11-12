using System;
using System.ComponentModel.Design;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using ToolboxVSIX.ToolWindows;
using Task = System.Threading.Tasks.Task;

namespace ToolboxVSIX.Commands
{
    /// <summary>
    /// Команда для показа окна инструментов Workflow Activities
    /// </summary>
    internal sealed class ShowToolWindowCommand
    {
        /// <summary>
        /// ID команды
        /// </summary>
        public const int CommandId = 0x0100;

        /// <summary>
        /// GUID набора команд
        /// </summary>
        public static readonly Guid CommandSet = new Guid("c1d93f42-5d8e-44a2-9c70-8b23c276b5f1");

        /// <summary>
        /// Поставщик сервисов VS
        /// </summary>
        private readonly AsyncPackage package;

        /// <summary>
        /// Инициализирует новый экземпляр класса ShowToolWindowCommand.
        /// </summary>
        /// <param name="package">Пакет-владелец, не может быть null.</param>
        /// <param name="commandService">Сервис команд для добавления команды, не может быть null.</param>
        private ShowToolWindowCommand(AsyncPackage package, OleMenuCommandService commandService)
        {
            this.package = package ?? throw new ArgumentNullException(nameof(package));
            commandService = commandService ?? throw new ArgumentNullException(nameof(commandService));

            var menuCommandID = new CommandID(CommandSet, CommandId);
            var menuItem = new MenuCommand(this.Execute, menuCommandID);
            commandService.AddCommand(menuItem);
        }

        /// <summary>
        /// Получает экземпляр команды.
        /// </summary>
        public static ShowToolWindowCommand Instance
        {
            get;
            private set;
        }

        /// <summary>
        /// Получает поставщик сервисов из пакета-владельца.
        /// </summary>
        private Microsoft.VisualStudio.Shell.IAsyncServiceProvider ServiceProvider
        {
            get
            {
                return this.package;
            }
        }

        /// <summary>
        /// Инициализирует синглтон экземпляра команды.
        /// </summary>
        /// <param name="package">Пакет-владелец, не может быть null.</param>
        public static async Task InitializeAsync(AsyncPackage package)
        {
            // Переключаемся на основной поток - пакет инициализации требует основного потока.
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(package.DisposalToken);

            OleMenuCommandService commandService = await package.GetServiceAsync(typeof(IMenuCommandService)) as OleMenuCommandService;
            Instance = new ShowToolWindowCommand(package, commandService);
        }

        /// <summary>
        /// Показывает окно инструментов при вызове пункта меню.
        /// </summary>
        /// <param name="sender">Отправитель события.</param>
        /// <param name="e">Аргументы события.</param>
        private void Execute(object sender, EventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                // Получаем окно инструментов. Если оно уже существует, оно будет возвращено.
                // Если нет - будет создано новое.
                ToolWindowPane window = this.package.FindToolWindow(typeof(WorkflowToolWindow), 0, true);
                if ((null == window) || (null == window.Frame))
                {
                    throw new NotSupportedException("Не удалось создать окно инструментов");
                }

                IVsWindowFrame windowFrame = (IVsWindowFrame)window.Frame;
                Microsoft.VisualStudio.ErrorHandler.ThrowOnFailure(windowFrame.Show());

                LogInfo("Окно инструментов Workflow Activities открыто");
            }
            catch (Exception ex)
            {
                LogError($"Ошибка при открытии окна инструментов: {ex.Message}");
                
                // Показываем пользователю сообщение об ошибке
                VsShellUtilities.ShowMessageBox(
                    this.package,
                    $"Не удалось открыть окно инструментов Workflow Activities:\n{ex.Message}",
                    "Ошибка",
                    OLEMSGICON.OLEMSGICON_CRITICAL,
                    OLEMSGBUTTON.OLEMSGBUTTON_OK,
                    OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_FIRST);
            }
        }

        /// <summary>
        /// Логирование информации
        /// </summary>
        private void LogInfo(string message)
        {
            System.Diagnostics.Debug.WriteLine($"[ToolboxVSIX.Command] INFO: {message}");
        }

        /// <summary>
        /// Логирование ошибок
        /// </summary>
        private void LogError(string message)
        {
            System.Diagnostics.Debug.WriteLine($"[ToolboxVSIX.Command] ERROR: {message}");
        }
    }
}