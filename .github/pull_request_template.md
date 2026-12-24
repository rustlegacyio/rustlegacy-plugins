## What it does

<!-- One or two sentences in English: what changes for the players, and for the server owner. Other languages are welcome below it. -->

## Tested

- Rust Legacy version:
- [ ] On a server or a lobby, as the host
- [ ] With a second player who joined (the host's camera, admin rights and files are not theirs)
- [ ] After a restart of the server, if the plugin keeps anything
- [ ] After a wipe, if the plugin keeps anything

<!-- A picture or a short video helps a lot. -->

## Before you send it

For a plugin:

- [ ] One plugin per pull request, as one file: `plugins/<Name>.cs`, with a class of the same name
- [ ] `Description` is in English
- [ ] No client addon here: it goes on the Workshop ([how](https://github.com/rustlegacyio/rustlegacy-plugins/blob/main/GUIDE.md#plugins-in-a-workshop-addon))
For the API (`api/`):

- [ ] The comment of the hook says when it runs and what each answer does, and `GUIDE.md` has it
- [ ] No existing hook changes its name or parameters
- [ ] For a new hook, where the game should call it:

For both:

- [ ] Every picture, model and sound is mine or has a license that lets the game ship it, and I say which
- [ ] I agree to publish it under this repository's [MIT license](https://github.com/rustlegacyio/rustlegacy-plugins/blob/main/LICENSE)
