# Contributing

Bug reports, fixes, new plugins and new hooks are welcome.

This repository is a copy of two folders of the game: its plugins, and the plugin API in [`api/`](../api). A plugin accepted here ships with Rust Legacy, so a pull request is reviewed like the game's own code.

## What goes here

| You have | Where it goes |
|---|---|
| A plugin: one `.cs` file that runs on the server | A pull request here, in `plugins/` |
| A fix for a plugin, the guide or the recipes | A pull request here |
| Something with its own models, sounds or client script | Your own [Workshop addon](../GUIDE.md#plugins-in-a-workshop-addon): this repository can't hold addons |
| Something the plugin API can't do yet | A [hook request](https://github.com/rustlegacyio/rustlegacy-plugins/issues/new?template=hook.yml), or a pull request in `api/` |
| Any other idea | An [issue](https://github.com/rustlegacyio/rustlegacy-plugins/issues/new/choose) |

For a large plugin, open an issue first. It may already be planned, or fit better in the game itself.

## A new hook or function

You don't need to write code: a [hook request](https://github.com/rustlegacyio/rustlegacy-plugins/issues/new?template=hook.yml) is enough, and everyone can follow it.

To write it yourself, send a pull request in `api/`:

- **A function made from what the API already has**: write it in `api/RustPlugin.cs`. Nothing else is needed on our side.
- **A hook**: add the `virtual` method to `api/RustPlugin.cs`, with a comment that says when it runs and what each answer does, and the method that calls it to `api/PluginHost.cs`.
  The place in the game that raises it is private: say where you expect it ("just before a door opens"), and we add that line.
- **Both**: add it to the tables of `GUIDE.md`.

Names follow the ones there: `On...` tells a plugin that something happened, `Can...` asks it. `Can...` returns `bool?`, and `null` leaves the game's own rule.
A hook that would run every frame, or for every player several times a second, needs a good reason. Existing hooks keep their name and parameters: published plugins use them.

| Label | Meaning |
|---|---|
| `requested` | Not decided yet |
| `accepted` | We will add it |
| `in next update` | In the game's code, not released yet |
| `released` | In the game: the comment says which version |
| `declined` | We won't, and the comment says why |

## What we look at

- **Players who join.** A plugin runs on the server. Anything that reads the camera, the keyboard or the screen reads the host's.
- **Cost.** It runs on full servers. Prefer an event (`OnBuilt`, `OnBuildingDestroyed`...) to a scan of the whole map on a timer.
- **The server log.** Every command is a line in it. Send one when something changes, not on a timer.
- **Cheating.** The server decides. Check again on the server what a client asks for.
- **Restarts and wipes.** Say what is kept, and clear it on a wipe.
- **The game's rules.** Damage, raid protection and building limits still apply.

## What happens to a pull request

1. The **check** runs: files in the right place, C# that reads correctly, nothing the script engine is known to refuse. It can't compile against the game, whose code is private: we do that during the review.
2. A maintainer reviews it. A new commit needs a new approval.
3. Once approved, we add it to the game and merge it here. It reaches players with the next update.

Run the check yourself with the [.NET 10 SDK](https://dotnet.microsoft.com/download):

```
dotnet run --file .github/check.cs -- plugins/MyPlugin.cs
```

Found a way to cheat, crash a server or read what a plugin should not? Don't open an issue: [report it privately](SECURITY.md).

Never put a webhook URL, a key or a password in a plugin: settings go in `plugins/config/<Name>.json`, on the server.
