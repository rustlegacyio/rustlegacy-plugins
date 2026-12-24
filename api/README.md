# The plugin API

The code behind the plugins of [Rust Legacy](https://rustlegacy.io), under this repository's [MIT license](../LICENSE). To write a plugin, you only need the [guide](../GUIDE.md).

| File | What it is |
|---|---|
| [RustPlugin.cs](RustPlugin.cs) | The class every plugin derives from: all the hooks and functions |
| [PluginHost.cs](PluginHost.cs) | Loads the plugins and calls their hooks: in which order, and who wins when two of them answer |
| `Plugin*.cs` | What a plugin makes: menus, HUD, chat lines, items, props, mobs, vehicles, zones, rooms |

## Ask for a hook

Open a [hook request](https://github.com/rustlegacyio/rustlegacy-plugins/issues/new?template=hook.yml), or send a pull request here: [how](../.github/CONTRIBUTING.md#a-new-hook-or-function).

## What to know

- This is a copy of a folder of the game, updated from it. Types such as `RustPlayer` or `ItemContainer` belong to the game, whose code is private: **this folder does not compile alone.**
- An accepted hook reaches servers with the next update of the game. The code here can be ahead of the released version.
