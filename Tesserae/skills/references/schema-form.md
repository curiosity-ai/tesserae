---
name: schema-form
description: A validated form built at run time from a JSON Schema, returning JSON. Use for agent questions, tool arguments or plugin settings in a Tesserae (C#/Transpose) app.
---

# SchemaForm

For a C# type known at compile time use `PropertyGrid`.

## Create

- `UI.SchemaForm(string schema)` — an `object` schema as JSON text.

| In the schema | Drawn as |
|---|---|
| `string` (`minLength`, `maxLength`, `pattern`; `format` `email`, `uri`, `date`, `date-time`) | text field; a text area above 200 characters |
| `string` with `enum` (and `enumNames`), or `oneOf` of `const` / `title` / `description` | radio buttons up to 5, else a dropdown |
| `number`, `integer` (`minimum`, `maximum`) | number field |
| `boolean` | check box |
| `array` whose `items` have `enum` or `anyOf` (`minItems`, `maxItems`) | check boxes |

`title`, `description`, `default` and `required` are read. Anything else (a nested object) is named with a note; when it is
required the form cannot be sent.

## Key configuration

- `.OnSubmit(Action<string>)` — the answers as a JSON object, once they pass. Empty optional fields are left out.
- `.SubmitText(string)`, `.Commands(params IComponent[])` (more buttons), `.HideFooter()` and `.Submit()` for a dialog with its own.
- `.Validate()`, `.IsValid`, `.ToJson()`, `.OnChange(Action)`, `.Disabled(bool = true)`.
- `.Schema(string)` — another one. `.SchemaError` — why it could not be read; it never throws.

A field is judged once it was submitted, on a line kept for the message, so nothing moves.

## Example

```csharp
using static Tesserae.UI;

var form = SchemaForm(toolSchemaJson).SubmitText("Run tool").OnSubmit(json => Run(json));
```

## Related

- `property-grid.md`
- `questionnaire.md`
- `validator.md`
- `form.md`
