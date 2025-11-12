using System;
using System.Runtime.InteropServices;
using Microsoft.VisualStudio.Shell;

namespace ToolboxVSIX.ToolWindows
{
    /// <summary>
    /// Окно инструментов для Workflow активностей
    /// </summary>
    [Guid("12345678-1234-1234-1234-123456789012")]
    public class WorkflowToolWindow : ToolWindowPane
    {
        /// <summary>
        /// Инициализирует новый экземпляр класса WorkflowToolWindow.
        /// </summary>
        public WorkflowToolWindow() : base(null)
        {
            this.Caption = "Workflow Activities Toolbox";
        }

        /// <summary>
        /// Инициализация содержимого окна после создания
        /// </summary>
        protected override void Initialize()
        {
            base.Initialize();
            
            // Создаем пользовательский контрол с ServiceProvider из пакета
            // Package устанавливается автоматически VS Framework
            var serviceProvider = this.Package as IServiceProvider ?? ServiceProvider.GlobalProvider;
            this.Content = new WorkflowToolWindowControl(serviceProvider);
        }
    }
}