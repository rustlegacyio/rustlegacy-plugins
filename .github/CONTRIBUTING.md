# Contributing

Bug reports, fixes and new plugins are welcome.

This repository is a copy of the plugins folder of the game. A plugin accepted here ships with Rust Legacy, so a pull request is reviewed like the game's own code.

## What goes here

| You have | Where it goes |
|---|---|
| A plugin: one `.cs` file that runs on the server | A pull request here, in `plugins/` |
| A fix for a plugin, the guide or the recipes | A pull request here |
| Something with its own models, sounds or client script | Your own [Workshop addon](../GUIDE.md#plugins-in-a-workshop-addon): this repository can't hold addons |
| An idea, or something the plugin API can't do yet | An [issue](https://github.com/rustlegacyio/rustlegacy-plugins/issues/new/choose) |

For a large plugin, open an issue first. It may already be planned, or fit better in the game itself.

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

Never put a webhook URL, a key or a password in a plugin: settings go in `plugins/config/<Name>.json`, on the server.
