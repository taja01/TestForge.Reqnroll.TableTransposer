using EnvDTE;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using System;
using System.Collections.Generic;
using System.ComponentModel.Design;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Task = System.Threading.Tasks.Task;

namespace VSTableTransformExtension
{
    /// <summary>
    /// Command handler
    /// </summary>
    internal sealed class TransformCommand
    {
        /// <summary>
        /// Command ID.
        /// </summary>
        public const int CommandId = 0x0100;

        /// <summary>
        /// Command menu group (command set GUID).
        /// </summary>
        public static readonly Guid CommandSet = new Guid("f470b6fc-0b1c-4a6f-84b3-0aa8a181ad0d");

        /// <summary>
        /// VS Package that provides this command, not null.
        /// </summary>
        private readonly AsyncPackage package;

        /// <summary>
        /// Initializes a new instance of the <see cref="TransformCommand"/> class.
        /// Adds our command handlers for menu (commands must exist in the command table file)
        /// </summary>
        /// <param name="package">Owner package, not null.</param>
        /// <param name="commandService">Command service to add command to, not null.</param>
        private TransformCommand(AsyncPackage package, OleMenuCommandService commandService)
        {
            this.package = package ?? throw new ArgumentNullException(nameof(package));
            commandService = commandService ?? throw new ArgumentNullException(nameof(commandService));

            var menuCommandID = new CommandID(CommandSet, CommandId);
            var menuItem = new MenuCommand(this.Execute, menuCommandID);
            commandService.AddCommand(menuItem);
        }

        /// <summary>
        /// Gets the instance of the command.
        /// </summary>
        public static TransformCommand Instance
        {
            get;
            private set;
        }

        /// <summary>
        /// Gets the service provider from the owner package.
        /// </summary>
        private Microsoft.VisualStudio.Shell.IAsyncServiceProvider ServiceProvider
        {
            get
            {
                return this.package;
            }
        }

        /// <summary>
        /// Initializes the singleton instance of the command.
        /// </summary>
        /// <param name="package">Owner package, not null.</param>
        public static async Task InitializeAsync(AsyncPackage package)
        {
            // Switch to the main thread - the call to AddCommand in TransformCommand's constructor requires
            // the UI thread.
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(package.DisposalToken);

            OleMenuCommandService commandService = await package.GetServiceAsync(typeof(IMenuCommandService)) as OleMenuCommandService;
            Instance = new TransformCommand(package, commandService);
        }

        /// <summary>
        /// This function is the callback used to execute the command when the menu item is clicked.
        /// See the constructor to see how the menu item is associated with this function using
        /// OleMenuCommandService service and MenuCommand class.
        /// </summary>
        /// <param name="sender">Event sender.</param>
        /// <param name="e">Event args.</param>
        private void Execute(object sender, EventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                var dte = Package.GetGlobalService(typeof(DTE)) as DTE;
                var document = dte?.ActiveDocument;
                if (document == null || document.ReadOnly)
                {
                    ShowWarning("Open a writable text document and select a table first.");
                    return;
                }

                if (!(document.Object("TextDocument") is TextDocument textDocument))
                {
                    ShowWarning("The active document is not a text document.");
                    return;
                }

                var startPoint = textDocument.Selection.TopPoint.CreateEditPoint();
                var endPoint = textDocument.Selection.BottomPoint.CreateEditPoint();
                if (startPoint.AbsoluteCharOffset == endPoint.AbsoluteCharOffset)
                {
                    ShowWarning("Select the table rows to transform.");
                    return;
                }

                // An end point at the start of a line excludes that line from the selection.
                if (endPoint.LineCharOffset == 1 && endPoint.Line > startPoint.Line)
                    endPoint.LineUp(1);
                startPoint.StartOfLine();
                endPoint.EndOfLine();

                var selectedText = startPoint.GetText(endPoint);
                var page = (OptionsPage)package.GetDialogPage(typeof(OptionsPage));
                if (!TableTransformer.TryTransform(selectedText, page.FirstHeader, page.SecondHeader, out var transformed, out var error))
                {
                    ShowWarning(error);
                    return;
                }

                startPoint.ReplaceText(endPoint, transformed, 0);
            }
            catch (COMException ex)
            {
                ShowWarning("Unable to transform the selected text: " + ex.Message);
            }
        }

        private void ShowWarning(string message)
        {
            VsShellUtilities.ShowMessageBox(
                this.package, message, "Table Transform", OLEMSGICON.OLEMSGICON_WARNING,
                OLEMSGBUTTON.OLEMSGBUTTON_OK, OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_FIRST);
        }
    }

    internal static class TableTransformer
    {
        internal static bool TryTransform(string text, string firstHeader, string secondHeader, out string result, out string error)
        {
            result = null;
            error = null;
            if (string.IsNullOrEmpty(text))
            {
                error = "Select a complete table with a header and at least one data row.";
                return false;
            }

            var newlineIndex = text.IndexOfAny(new[] { '\r', '\n' });
            if (newlineIndex < 0)
            {
                error = "Select a complete table with at least two rows.";
                return false;
            }

            var newline = text[newlineIndex] == '\r' && newlineIndex + 1 < text.Length && text[newlineIndex + 1] == '\n' ? "\r\n" : text[newlineIndex].ToString();
            var hasTrailingNewline = text.EndsWith("\r", StringComparison.Ordinal) || text.EndsWith("\n", StringComparison.Ordinal);
            var lines = text.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None)
                .Where(line => !string.IsNullOrWhiteSpace(line)).ToList();

            var rows = new List<List<string>>();
            foreach (var line in lines)
            {
                if (!TryParseRow(line, out var cells) || cells.Count < 1)
                {
                    error = "Each selected row must be a complete pipe-delimited table row with at least one cell.";
                    return false;
                }
                rows.Add(cells);
            }

            if (rows.Count < 2 || rows.Any(row => row.Count != rows[0].Count))
            {
                error = "Select a header and at least one data row; all rows must have the same number of cells.";
                return false;
            }

            var vertical = rows[0].Count == 2 && (rows.Count > 2 ||
                string.Equals(rows[0][0], firstHeader?.Trim(), StringComparison.OrdinalIgnoreCase));
            var outputRows = new List<List<string>>();
            if (vertical)
            {
                outputRows.Add(rows.Skip(1).Select(row => row[0]).ToList());
                outputRows.Add(rows.Skip(1).Select(row => row[1]).ToList());
            }
            else if (rows.Count == 2)
            {
                if (!IsValidHeader(firstHeader) || !IsValidHeader(secondHeader))
                {
                    error = "Configure non-empty column headers without pipes or line breaks in the extension options.";
                    return false;
                }
                outputRows.Add(new List<string> { firstHeader.Trim(), secondHeader.Trim() });
                foreach (var i in Enumerable.Range(0, rows[0].Count).OrderBy(index => rows[0][index]))
                    outputRows.Add(new List<string> { rows[0][i], rows[1][i] });
            }
            else
            {
                error = "Select either a two-row horizontal table or a two-column vertical table.";
                return false;
            }

            var firstIndent = lines[0].Substring(0, lines[0].Length - lines[0].TrimStart().Length);
            var laterIndent = firstIndent.Length > 0 ? firstIndent : lines[1].Substring(0, lines[1].Length - lines[1].TrimStart().Length);
            result = string.Join(newline, outputRows.Select((row, i) => (i == 0 ? firstIndent : laterIndent) + "| " + string.Join(" | ", row) + " |"));
            if (hasTrailingNewline)
                result += newline;
            return true;
        }

        private static bool IsValidHeader(string header)
        {
            return !string.IsNullOrWhiteSpace(header) && header.IndexOfAny(new[] { '|', '\r', '\n' }) < 0;
        }

        private static bool TryParseRow(string line, out List<string> cells)
        {
            cells = new List<string>();
            var trimmed = line.Trim();
            if (trimmed.Length < 2 || trimmed[0] != '|')
                return false;

            var cell = new StringBuilder();
            var backslashes = 0;
            for (var i = 1; i < trimmed.Length; i++)
            {
                var c = trimmed[i];
                if (c == '|' && backslashes % 2 == 0)
                {
                    cells.Add(cell.ToString().Trim());
                    cell.Clear();
                }
                else
                {
                    cell.Append(c);
                }
                backslashes = c == '\\' ? backslashes + 1 : 0;
            }
            return trimmed[trimmed.Length - 1] == '|' && cell.Length == 0;
        }
    }
}
