# Table Transposer

A Visual Studio extension that converts a selected two-row table into a two-column property/value table, and back. Select text spanning the table rows in an editor, right-click, and choose **Transform Table**. You do not need to select the full width of each row: the command expands the selection to whole lines. A selection ending at the beginning of the next line does not include that line.

For example, with the default headers:

```gherkin
| name | age |
| Ada  | 42  |
```

becomes:

```gherkin
| property | value |
| age | 42 |
| name | Ada |
```

Configure the output headers under **Tools > Options > Transform Specflow table config > Options**. A vertical table's first row is treated as its header and omitted when converting to horizontal form.

A two-row, two-column table is ambiguous. If its first cell matches the configured first column header (case-insensitively), it is treated as vertical; otherwise it is treated as horizontal. For example, with the default header, a horizontal table whose first column is named `property` will be interpreted as vertical in this case.

The selected lines must contain complete pipe-delimited rows with the same number of cells. Select every row of the table, including its header. Empty or whitespace-only selected lines are ignored during validation and removed when the table is transformed. Escaped pipes (`\|`) remain part of a cell. The expanded lines are validated before editing; invalid selections are rejected without replacing the text. Horizontal-to-vertical conversion sorts by property name using the current culture; vertical-to-horizontal conversion preserves field order. Duplicate fields and the selected lines' newline style are retained; cell padding is normalized.

## Build and tests

Open `VSExtension.slnx` in Visual Studio with the Visual Studio extension development workload and the .NET Framework 4.8 targeting pack. Build the solution and run `VSTableTransformExtension.Tests` in Test Explorer. The VSIX installation targets are specified in `TestForge.Reqnroll.TableTransposer\source.extension.vsixmanifest`.
