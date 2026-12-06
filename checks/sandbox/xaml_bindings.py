"""Turns the bindings in the app's XAML into C# the compiler can check.

Nothing here compiles XAML; only Windows can. But most of what goes wrong in
XAML written without a compiler is a binding: a property that isn't there, has
the wrong type, or can't be set. So this reads every {x:Bind ...} and every
event handler out of the .xaml files and writes, for each, the line of C# the
XAML compiler would in effect write: read the property into a variable of the
type the control wants, assign it back if the binding is two-way, take the
method as a delegate if it is an event. App/XamlBindings.g.cs is the result,
and building checks/sandbox/App then says whether they all hold.

It writes the rest of what the XAML compiler would generate for each class
that the C# beside it uses: InitializeComponent, and a field for each named
element, of the element's own type.

It also checks that every {StaticResource} names a key App.xaml defines or one
of WinUI's own (the short list below, taken on trust).

    python checks/sandbox/xaml_bindings.py
"""
import pathlib
import re
import sys
import xml.etree.ElementTree as ET

HERE = pathlib.Path(__file__).resolve().parent
APP = HERE.parent.parent / "windows" / "src" / "Tuner"
OUT = HERE / "App" / "XamlBindings.g.cs"

X = "{http://schemas.microsoft.com/winfx/2006/xaml}"
PRESENTATION = "http://schemas.microsoft.com/winfx/2006/xaml/presentation"

# The type a control's property takes, for the properties the views bind.
# Visibility is bool because x:Bind turns a bool into Visible or Collapsed.
TARGET_TYPES = {
    "Text": "string",
    "Header": "string",
    "Content": "object",
    "Visibility": "bool",
    "Value": "double",
    "IsOn": "bool",
    "IsExpanded": "bool",
    "IsChecked": "bool?",
    "SelectedIndex": "int",
    "ItemsSource": "object",
    "AutomationProperties.Name": "string",
}
EVENTS = {"Click"}

# WinUI's own resources that the views use by name. CaptionTextBlockFontSize
# and the three InfoBar resources were checked in the generic.xaml of the
# WinUI 2.6.5 NuGet package.
WINUI_STATIC = {
    "TitleTextBlockStyle", "BodyStrongTextBlockStyle", "BodyTextBlockStyle", "CaptionTextBlockStyle",
    "AccentButtonStyle", "CaptionTextBlockFontSize",
    "InfoBarIconFontSize", "InfoBarIconBackgroundGlyph", "InfoBarWarningIconGlyph",
}

BIND = re.compile(r"^\{x:Bind\s+([A-Za-z0-9_.]+)\s*((?:,\s*[A-Za-z]+\s*=\s*[A-Za-z0-9]+\s*)*)\}$")
STATIC = re.compile(r"^\{StaticResource\s+([A-Za-z0-9_]+)\}$")


def local(tag: str) -> str:
    return tag.rsplit("}", 1)[-1]


def csharp_type(tag: str) -> str | None:
    """The C# type of an element. WinUI's own elements are taken to be
    controls. One from Media or Shapes would need its namespace here, and the
    sandbox's build would say so by not finding the type."""
    namespace, _, name = tag[1:].partition("}")
    if namespace == PRESENTATION:
        return f"global::Microsoft.UI.Xaml.Controls.{name}"
    if namespace.startswith("using:"):
        return f"global::{namespace.removeprefix('using:')}.{name}"
    return None


def main() -> int:
    problems: list[str] = []
    app_keys = set(re.findall(r'x:Key="([^"]+)"', (APP / "App.xaml").read_text(encoding="utf-8")))

    classes: dict[str, list[str]] = {}
    fields: dict[str, list[str]] = {}
    for path in sorted(APP.rglob("*.xaml")):
        if "obj" in path.parts or "bin" in path.parts:
            continue
        root = ET.parse(path).getroot()
        x_class = root.get(X + "Class")
        default_mode = root.get(X + "DefaultBindMode", "OneTime")
        lines = classes.setdefault(x_class, []) if x_class else []
        named = fields.setdefault(x_class, []) if x_class else []
        count = 0
        for element in root.iter():
            if element is not root and (field := element.get(X + "Name") or element.get("Name")):
                if kind := csharp_type(element.tag):
                    named.append(f"        private {kind} {field};")
                else:
                    problems.append(f"{path.name}: can't tell the C# type of {local(element.tag)} {field}")
            for name, value in element.attrib.items():
                attribute = local(name)
                static = STATIC.match(value)
                if static and static.group(1) not in app_keys | WINUI_STATIC:
                    problems.append(f"{path.name}: {{StaticResource {static.group(1)}}} isn't defined in App.xaml")
                if "{x:Bind" not in value:
                    if attribute in EVENTS and x_class:
                        lines.append(f"        global::System.Action<object, global::Microsoft.UI.Xaml.RoutedEventArgs> handler{count} = {value};")
                        count += 1
                    continue
                bind = BIND.match(value.strip())
                if not bind:
                    problems.append(f"{path.name}: can't read {attribute}=\"{value}\"")
                    continue
                source, options = bind.group(1), bind.group(2)
                mode = dict(re.findall(r"([A-Za-z]+)\s*=\s*([A-Za-z0-9]+)", options)).get("Mode", default_mode)
                where = f"{local(element.tag)}.{attribute}"
                if attribute in EVENTS:
                    lines.append(f"        global::System.Action handler{count} = {source};  // {where}")
                elif attribute in TARGET_TYPES:
                    kind = TARGET_TYPES[attribute]
                    lines.append(f"        {kind} value{count} = {source};  // {where}, {mode}")
                    if mode == "TwoWay":
                        lines.append(f"        {source} = value{count};")
                else:
                    problems.append(f"{path.name}: {where} is bound, and this script doesn't know that property's type. Add it to TARGET_TYPES.")
                count += 1
        print(f"{path.relative_to(APP)}: {count} bindings and handlers")

    text = [
        "// Written by checks/sandbox/xaml_bindings.py from the app's .xaml files: what the",
        "// XAML compiler would generate for each class, and a line for each binding or",
        "// event handler, as the compiler would use it.",
        "#pragma warning disable CS0219, CS0168, CS8600 // values that are only assigned",
        "#pragma warning disable CS0649 // a field the XAML would set",
        "",
    ]
    for x_class, lines in classes.items():
        namespace, _, name = x_class.rpartition(".")
        text += [f"namespace {namespace}", "{", f"    public partial class {name}", "    {"]
        if fields[x_class]:
            # The compiler's own fields have nullable checks off.
            text += ["#nullable disable", *fields[x_class], "#nullable restore"]
        text += ["        public void InitializeComponent() { }", "",
                 "        private void XamlBindings()", "        {"]
        text += ["    " + line for line in lines]
        text += ["        }", "    }", "}", ""]
    OUT.write_text("\n".join(text), encoding="utf-8", newline="\n")

    for problem in problems:
        print("PROBLEM:", problem)
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
