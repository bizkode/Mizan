namespace Mizan.Core.Localization;

public static partial class Strings
{
    static void AddMasterData(Dictionary<string, (string En, string Am)> t)
    {
        Add(t, "master.title", "Master data", "አጠቃላይ መረጃ");
        Add(t, "master.customers", "Customers", "ደንበኞች");
        Add(t, "master.materials", "Materials", "ዕቃዎች");
        Add(t, "master.vehicles", "Vehicles", "ተሽከርካሪዎች");
        Add(t, "master.locations", "Places", "ቦታዎች");
        Add(t, "master.users", "Users", "ተጠቃሚዎች");
        Add(t, "master.company", "Company", "ድርጅት");

        Add(t, "master.new", "New", "አዲስ");
        Add(t, "master.save", "Save", "አስቀምጥ");
        Add(t, "master.delete", "Delete", "ሰርዝ");
        Add(t, "master.saved", "Saved.", "ተቀምጧል።");
        Add(t, "master.deleted", "Deleted.", "ተሰርዟል።");
        Add(t, "master.select_hint", "Select an entry on the left to edit it, or press New.", "ለማስተካከል በግራ በኩል ያለውን ይምረጡ፣ ወይም 'አዲስ' ይጫኑ።");
        Add(t, "master.admin_only", "Only administrators can open this screen.", "ይህን ገጽ መክፈት የሚችሉት አስተዳዳሪዎች ብቻ ናቸው።");
        Add(t, "master.active", "Active", "ንቁ");
        Add(t, "master.show_inactive", "Show disabled entries", "የታገዱትንም አሳይ");
        Add(t, "master.name", "Name", "ስም");
        Add(t, "master.phone", "Phone", "ስልክ");
        Add(t, "master.tin", "TIN number", "የቲን ቁጥር");
        Add(t, "master.address", "Address", "አድራሻ");
        Add(t, "master.code", "Code", "ኮድ");
        Add(t, "master.unit", "Unit", "መለኪያ");
        Add(t, "master.plate", "License plate", "የታርጋ ቁጥር");
        Add(t, "master.default_customer", "Usual customer", "የተለመደ ደንበኛ");
        Add(t, "master.tare", "Last known empty weight (kg)", "የመጨረሻው የሚታወቅ ባዶ ክብደት (ኪ.ግ)");
        Add(t, "master.notes", "Notes", "ማስታወሻ");
        Add(t, "master.username", "User name", "የተጠቃሚ ስም");
        Add(t, "master.fullname", "Full name", "ሙሉ ስም");
        Add(t, "master.role", "Role", "ሚና");
        Add(t, "master.password", "Password", "የይለፍ ቃል");
        Add(t, "master.password_confirm", "Repeat password", "የይለፍ ቃሉን ይድገሙ");
        Add(t, "master.password_new_hint", "A password is required for a new user.", "ለአዲስ ተጠቃሚ የይለፍ ቃል ያስፈልጋል።");
        Add(t, "master.password_keep_hint", "Leave empty to keep the current password.", "አሁን ያለውን የይለፍ ቃል ለማስቀጠል ባዶ ይተዉ።");
        Add(t, "master.disable_user", "Disable account", "መለያውን አግድ");
        Add(t, "master.enable_user", "Enable account", "መለያውን አንቃ");
        Add(t, "master.company_name", "Company name", "የድርጅት ስም");
        Add(t, "master.company_logo", "Logo on receipts", "በደረሰኝ ላይ ያለ አርማ");
        Add(t, "master.logo_choose", "Choose logo...", "አርማ ይምረጡ...");
        Add(t, "master.logo_remove", "Remove logo", "አርማውን አስወግድ");
        Add(t, "master.logo_none", "No logo: receipts show the company name only.", "አርማ የለም፦ ደረሰኞች የድርጅቱን ስም ብቻ ያሳያሉ።");
        Add(t, "master.logo_hint", "JPG or PNG. It is printed at the top of every receipt.", "JPG ወይም PNG። በእያንዳንዱ ደረሰኝ ላይኛው ክፍል ይታተማል።");
        Add(t, "master.logo_pick_title", "Choose the company logo", "የድርጅቱን አርማ ይምረጡ");
        Add(t, "master.logo_filter", "Pictures", "ስዕሎች");
        Add(t, "master.logo_saved", "The logo was saved. It is printed on the next receipt.", "አርማው ተቀምጧል። በሚቀጥለው ደረሰኝ ላይ ይታተማል።");
        Add(t, "master.logo_removed", "The logo was removed.", "አርማው ተወግዷል።");
        Add(t, "master.company_read_only", "Only a Super-Admin or the Agent can change the company details and the logo.", "የድርጅቱን መረጃ እና አርማ መቀየር የሚችሉት ዋና አስተዳዳሪ ወይም ወኪል ብቻ ናቸው።");
        Add(t, "master.company_location", "Location", "አድራሻ");
        Add(t, "master.company_phones", "Phone numbers", "ስልክ ቁጥሮች");
        Add(t, "master.first_ticket", "First ticket number", "የመጀመሪያ የትኬት ቁጥር");
        Add(t, "master.first_ticket_locked", "Locked: tickets already exist.", "ተቆልፏል፦ ትኬቶች ቀድሞ አሉ።");
        Add(t, "master.delete_title", "Delete", "ሰርዝ");
        Add(t, "master.delete_vehicle", "Delete the vehicle {0}?", "ተሽከርካሪ {0} ይሰረዝ?");
        Add(t, "master.delete_location", "Delete the place {0}?", "ቦታ {0} ይሰረዝ?");
        Add(t, "master.customer_unknown", "The customer '{0}' does not exist. Add it first on the Customers tab.", "ደንበኛ '{0}' የለም። መጀመሪያ በደንበኞች ገጽ ላይ ያስገቡት።");
        Add(t, "master.tare_invalid", "The empty weight must be a number greater than 0.", "ባዶ ክብደት ከ0 በላይ ቁጥር መሆን አለበት።");
        Add(t, "master.fee_invalid", "The fee must be a number, for example 150.00.", "ክፍያው ቁጥር መሆን አለበት፣ ለምሳሌ 150.00።");
    }
}
