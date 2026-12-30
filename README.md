# Tesserae

[![NuGet](https://img.shields.io/nuget/v/Tesserae.svg)](https://www.nuget.org/packages/Tesserae) [![Build Status](https://dev.azure.com/curiosity-ai/mosaik/_apis/build/status/h5.tesserae?branchName=master)](https://dev.azure.com/curiosity-ai/mosaik/_build/latest?definitionId=42&branchName=master)

**Build web applications entirely in C#.** Tesserae is a strongly typed UI toolkit whose components you create, configure and compose in C#. The [Transpose](https://github.com/curiosity-ai/transpose) compiler turns your code into JavaScript that runs in the browser.

[**Documentation**](https://docs.curiosity.ai/tesserae) · [**Live samples**](https://curiosity-ai.github.io/tesserae/)

```csharp
using Tesserae;
using static Tesserae.UI;

public static class Program
{
    private static void Main()
    {
        var count = new SettableObservable<int>(0);

        MountCenteredToBody(
            VStack().AlignItemsCenter().Gap(16.px()).Children(
                TextBlock(count, c => $"Count: {c}").Large().SemiBold(),
                HStack().Gap(8.px()).Children(
                    Button("Reset").OnClick(() => count.Value = 0),
                    Button("Add").Primary().OnClick(() => count.Value++))));
    }
}
```

## What you get

- **Components for whole applications**: inputs and forms, navigation, lists and tables, search, dialogs, date and time, charts and diagrams, media, and AI chat.
- **A fluent API**: chain methods to configure any component, with the compiler and your IDE checking every call.
- **Layout in C#**: stacks, grids, split views and dockable panes, with sizing and spacing helpers that work on every component.
- **Reactive state**: bind text and inputs to observables, and re-render only the parts that change.
- **Routing**: hash-based routes for single-page applications.
- **Theming**: light and dark modes, your own colors, or a complete theme from a package.

## Getting started

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

1. Install the Transpose compiler, and `dotnet-serve` to run your app locally:

   ```bash
   dotnet tool update --global Transpose.Compiler
   dotnet tool update --global dotnet-serve
   ```

2. In a new folder, create `MyApp.csproj`. Use the latest version of [Transpose.Build.Target](https://www.nuget.org/packages/Transpose.Build.Target):

   ```xml
   <Project Sdk="Transpose.Build.Target/26.10.7421">
     <PropertyGroup>
       <TargetFramework>netstandard2.0</TargetFramework>
     </PropertyGroup>
   </Project>
   ```

3. Next to it, create `tps.json`, which configures the compiler's output:

   ```json
   {
     "output": "$(OutDir)/tps/",
     "fileName": "app.js",
     "html": { "disabled": false, "title": "My App" }
   }
   ```

4. Save the example above as `Program.cs`, then add Tesserae and build:

   ```bash
   dotnet add package Tesserae
   dotnet build
   ```

5. Serve the output and open `http://localhost:5000`:

   ```bash
   cd bin/Debug/netstandard2.0/tps/
   dotnet serve --port 5000
   ```

## Themes

Switch between light and dark with `UI.Theme.Light()` and `UI.Theme.Dark()`.

To change the whole look, add a theme package and activate it at run time:

```bash
dotnet add package Tesserae.Themes.Curiosity
```

```csharp
using Tesserae.Themes.Curiosity;

await UI.Theme.SetCustomTheme(CuriosityTheme.Instance);
```

Browse all [theme packages on NuGet](https://www.nuget.org/packages?q=Tesserae.Themes), or try them in the [live samples](https://curiosity-ai.github.io/tesserae/).

## Using Claude Code

The package includes a [skill](https://github.com/curiosity-ai/tesserae/tree/master/Tesserae/skills) that teaches Claude Code the Tesserae API. If your project or one of its parent folders has a `.claude` folder, building installs the skill there and keeps it in step with your package version.

## Learn more

- [Core concepts](https://docs.curiosity.ai/tesserae/core-concepts)
- [Layout and alignment](https://docs.curiosity.ai/tesserae/get-started/layout-alignment)
- [Styling](https://docs.curiosity.ai/tesserae/get-started/styling), [custom styles](https://docs.curiosity.ai/tesserae/get-started/custom-styles) and [colors](https://docs.curiosity.ai/tesserae/get-started/colors)
- [Iconography](https://docs.curiosity.ai/tesserae/get-started/iconography)
- [Routing](https://docs.curiosity.ai/tesserae/get-started/routing)
- [Creating a component](https://docs.curiosity.ai/tesserae/extending/creating-a-component)
- [JavaScript interop](https://docs.curiosity.ai/tesserae/extending/javascript-interop)

## Building this repository

With the tools from step 1 installed, build the sample gallery and serve it:

```bash
git clone https://github.com/curiosity-ai/tesserae.git
cd tesserae
dotnet build Tesserae.Tests
cd Tesserae.Tests/bin/Debug/netstandard2.0/tps/
dotnet serve --port 5000
```

The toolkit is in `Tesserae/`, the samples are in `Tesserae.Tests/`, and each theme has its own `Tesserae.Themes.*` folder.

## License

[MIT](https://github.com/curiosity-ai/tesserae/blob/master/LICENSE)
