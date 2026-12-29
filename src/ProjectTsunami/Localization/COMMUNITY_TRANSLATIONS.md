# Adding a Project Tsunami translation

Use the `Localization` folder next to `ProjectTsunami.Runtime.dll` in your installed BepInEx or Unity Mod Manager package. Each shipped language can be updated by editing its existing XML file while the game is closed.

1. Copy `en.xml` to a new file in the same folder. Choose a unique locale identifier, such as `it` or `pt-BR`, and use it as the filename before `.xml`.
2. Set the `locale` on the root element to that exact identifier and add a `name` attribute in the language itself. The name appears in the in-game list.
3. Translate the text inside each `text` element. Preserve the `id` values, numbered placeholders such as `{0}`, and references to keyboard and controller controls. Save the file as UTF-8. In `panel.help` and `desk.keyMoved`, keep `{0}` for the active menu shortcut.
4. Start Torment and open Project Tsunami with your current shortcut. The default is **Ctrl+F10** with BepInEx alone or **Ctrl+Alt+F9** with Unity Mod Manager or Coexistence. Go to **Settings** and choose the language. The interface switches immediately and remembers the selection for your next session.

```xml
<?xml version="1.0" encoding="utf-8"?>
<localization locale="it" name="Italiano">
  <text id="nav.settings">Impostazioni</text>
  <text id="panel.loader">Caricatore di mod: {0}</text>
</localization>
```

The locale identifier can contain two or three ASCII letters, optionally followed by hyphen-separated groups of two to eight ASCII letters or digits, with up to 35 characters in total. Locale identifiers are unique regardless of case. The filename and XML locale must match exactly. A display name can contain up to 48 characters of plain text. Keep each catalog within 384 KiB and 1,536 entries, each entry within 1,200 characters, and the folder within 128 XML files. The menu can expose up to 24 community languages alongside the six shipped ones.

Missing entries and placeholders that differ from the English source fall back to English. At least one recognized entry with matching placeholders is needed for a community catalog to appear. If a selected community catalog is missing or rejected on a later launch, Project Tsunami uses English and retains the saved choice. Reinstall the catalog and restart to restore that choice. Check **Diagnostics** or the loader log for catalog rejections.

**Use game language** follows the six supported Torment game languages. Community selections affect Project Tsunami interface text. Torment's dialogue, voices, and own language setting continue to follow the game's settings.
