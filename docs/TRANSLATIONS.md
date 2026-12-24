# Translations (English and Amharic)

All texts are in `src/Mizan.Core/Localization/Strings.*.cs`, one file per area. A row has the key, the English text and the Amharic text on the same line:

```csharp
Add(t, "weigh.capture_first", "Capture 1st weight", "1ኛ ክብደት ውሰድ");
```

* To fix a word: change the text on that line. Nothing else.
* To add a text: add a row (both languages), then use it as `{loc:T weigh.new_key}` in XAML or `Localizer.Instance.Get("weigh.new_key")` in code. `{0}`, `{1}` are filled in by the program - keep them in both languages.
* The check program fails when a key is missing, used twice, has different `{0}` placeholders in the two languages, or when an Amharic text contains no Ethiopic letters. It also fails when a screen or a class uses a key that does not exist, so a typo can never reach a user.

**Please have the Amharic texts read once by a native speaker** (especially the error messages and the receipt labels): they were written for this project and are not professionally reviewed.

Receipts have their own language setting (*Settings > Printing > Receipt language*, English by default).
