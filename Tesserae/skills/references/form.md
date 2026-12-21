---
name: form
description: A real HTML form element around inputs, so that Enter submits and browser and third-party password managers recognise a sign-in and offer to save it. Use for sign-in, sign-up and change-password screens in a Tesserae (C#/Transpose) app.
---

# Form

Most Tesserae forms need no form element: a `Stack` of `Label`s and a `Validator` is enough. Use `Form` when the browser has to
know that a submission happened, which is what makes a password manager offer to save or update a password.

## Create

`UI.Form()`. It is a container: `.Add(...)` / `.Children(...)`.

## Key configuration

- `.OnSubmit((form, e) => ...)` — on Enter in an input or a click on a submit button. The browser's own navigation is always
  cancelled.
- `.SetAction(string url)` — the submission URL. Never requested; it scopes the saved credential to this host.
- `.SetMethod(string)` (default `post`), `.SetName(string)`, `.SetAutoComplete(string)`.
- A `Button` inside the form submits it, on a click and on Enter: do not also call `.Submit()` from it, which would submit twice. The buttons
  inside Tesserae's own fields (show password, browse, dictate) do not submit.
- `.Submit()` — submit from code, for a button outside the form.

## Example

```csharp
using static Tesserae.UI;

var user     = TextBox().AutoComplete("username");
var password = TextBox().Password(canReveal: true).AutoComplete("current-password");
var signIn   = Form().SetAction("/api/login");

signIn.OnSubmit((_, __) => SignIn(user.Text, password.Text))
      .Children(
          VStack().Gap(12.px()).Children(
              Label("User name").SetContent(user),
              Label("Password").SetContent(password),
              Button("Sign in").Primary()));
```

## Related

- TextBox — `text-box.md`
- Validator — `validator.md`
