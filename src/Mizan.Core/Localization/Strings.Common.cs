namespace Mizan.Core.Localization;

// Words used on every screen: window title, buttons, header, dialogs, language names.
public static partial class Strings
{
    static void AddCommon(Dictionary<string, (string En, string Am)> t)
    {
        Add(t, "app.title", "Mizan", "ሚዛን");
        Add(t, "app.subtitle", "Weighbridge management system", "የሚዛን መቆጣጠሪያ ሲስተም");
        Add(t, "app.developed_by", "Developed by Papi: +251 924939752", "ያበለጸገው ፓፒ: +251 924939752");

        Add(t, "common.ok", "OK", "እሺ");
        Add(t, "common.cancel", "Cancel", "ይቅር");
        Add(t, "common.yes", "Yes", "አዎ");
        Add(t, "common.no", "No", "አይ");
        Add(t, "common.close", "Close", "ዝጋ");
        Add(t, "common.save", "Save", "አስቀምጥ");
        Add(t, "common.required", "Required", "ያስፈልጋል");
        Add(t, "err.unexpected", "Something went wrong: {0}", "ችግር ተፈጥሯል፦ {0}");

        // header
        Add(t, "header.sign_out", "Sign out", "ውጣ");
        Add(t, "header.change_password", "Change password", "የይለፍ ቃል ቀይር");
        Add(t, "header.switch_theme", "Light / dark mode", "ብርሃን / ጨለማ ገጽታ");
        Add(t, "header.switch_language", "Language", "ቋንቋ");
        Add(t, "header.operator", "Signed in", "የገቡት");

        // password dialog
        Add(t, "password.title", "Change my password", "የይለፍ ቃሌን ቀይር");
        Add(t, "password.current", "Current password", "አሁን ያለው የይለፍ ቃል");
        Add(t, "password.new", "New password", "አዲስ የይለፍ ቃል");
        Add(t, "password.confirm", "Repeat new password", "አዲሱን የይለፍ ቃል ይድገሙ");
        Add(t, "password.change", "Change password", "የይለፍ ቃል ቀይር");
        Add(t, "password.changed", "Your password was changed.", "የይለፍ ቃልዎ ተቀይሯል።");

        // dialogs
        Add(t, "void.title", "Void ticket", "ትኬት ሰርዝ");
        Add(t, "void.prompt", "Why is ticket {0} ({1}) voided? Enter the reason.", "ትኬት {0} ({1}) የሚሰረዘው ለምንድነው? ምክንያቱን ያስገቡ።");
        Add(t, "dialog.print_failed_title", "Printing", "ማተም");
        Add(t, "dialog.file_saved", "File saved", "ፋይሉ ተቀምጧል");

        // names of the choices that are always written in their own language
        Add(t, "lang.english", "English", "English");
        Add(t, "lang.amharic", "አማርኛ", "አማርኛ");
        Add(t, "theme.light", "Light", "ብርሃን");
        Add(t, "theme.dark", "Dark", "ጨለማ");
    }

    static void AddNavigation(Dictionary<string, (string En, string Am)> t)
    {
        Add(t, "nav.weighing", "Weighing", "መመዘን");
        Add(t, "nav.reports", "Reports", "ሪፖርቶች");
        Add(t, "nav.master", "Master data", "አጠቃላይ መረጃ");
        Add(t, "nav.settings", "Settings", "ቅንብሮች");
        Add(t, "nav.menu", "Menu", "ምናሌ");
    }
}
