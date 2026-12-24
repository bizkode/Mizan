namespace Mizan.Core.Localization;

// The free trial, the lock overlays, the activation window, the Agent's trial settings.
public static partial class Strings
{
    static void AddLicense(Dictionary<string, (string En, string Am)> t)
    {
        // --- status line (header chip, licence card)
        Add(t, "license.status_licensed", "Licensed ({0}) until {1}", "ፈቃድ አለ ({0}) እስከ {1}");
        Add(t, "license.status_lifetime", "Licensed (lifetime)", "ፈቃድ አለ (የዕድሜ ልክ)");
        Add(t, "license.status_expired", "License expired on {0}", "ፈቃዱ በ{0} አብቅቷል");
        Add(t, "license.status_damaged", "License data is damaged", "የፈቃድ መረጃ ተበላሽቷል");
        Add(t, "license.status_trial_off", "Free trial is off", "ነጻ ሙከራ ጠፍቷል");
        Add(t, "license.status_trial_ended", "Free trial ended", "ነጻ ሙከራው አብቅቷል");
        Add(t, "license.chip_tooltip", "License - click for details or to enter a key", "ፈቃድ - ዝርዝር ለማየት ወይም ቁልፍ ለማስገባት ይጫኑ");

        // --- lock overlay
        Add(t, "lock.click_to_unlock", "Click to unlock", "ለመክፈት ይጫኑ");
        Add(t, "lock.feature", "This feature needs an activation key", "ይህ አገልግሎት የማግበሪያ ቁልፍ ያስፈልገዋል");

        // --- activation window
        Add(t, "license.popup_title", "Unlock all features", "ሁሉንም አገልግሎቶች ይክፈቱ");
        Add(t, "license.popup_intro", "Pick an offer and contact us to get your activation key, then paste it below.", "ጥቅል ይምረጡና የማግበሪያ ቁልፍ ለማግኘት ያነጋግሩን፣ ከዚያ ቁልፉን ከታች ይለጥፉ።");
        Add(t, "license.machine_code", "Your machine code", "የኮምፒውተርዎ ኮድ");
        Add(t, "license.machine_code_hint", "Send this code to us. The key we make works on this computer only.", "ይህንን ኮድ ይላኩልን። የምናዘጋጀው ቁልፍ በዚህ ኮምፒውተር ላይ ብቻ ይሰራል።");
        Add(t, "license.copy", "Copy", "ቅዳ");
        Add(t, "license.paste", "Paste", "ለጥፍ");
        Add(t, "license.activate", "Activate", "አግብር");
        Add(t, "license.close", "Close", "ዝጋ");
        Add(t, "license.offers_title", "Choose an offer", "ጥቅል ይምረጡ");
        Add(t, "license.plan_monthly", "Monthly", "ወርሃዊ");
        Add(t, "license.plan_monthly_hint", "Full access for one month", "ለአንድ ወር ሙሉ አገልግሎት");
        Add(t, "license.plan_annual", "Annual", "ዓመታዊ");
        Add(t, "license.plan_annual_hint", "Full access for one year", "ለአንድ ዓመት ሙሉ አገልግሎት");
        Add(t, "license.plan_lifetime", "Lifetime", "የዕድሜ ልክ");
        Add(t, "license.plan_lifetime_hint", "Pay once, use forever", "አንዴ ይክፈሉ፣ ለዘላለም ይጠቀሙ");
        Add(t, "license.contact_for_price", "Contact for price", "ዋጋውን ለማወቅ ያነጋግሩን");
        Add(t, "license.request_key", "Request this key by e-mail", "ይህን ቁልፍ በኢሜይል ይጠይቁ");
        Add(t, "license.contact_title", "Contact us", "ያነጋግሩን");
        Add(t, "license.contact_email", "E-mail", "ኢሜይል");
        Add(t, "license.contact_phone", "Phone", "ስልክ");
        Add(t, "license.contact_telegram", "Telegram", "ቴሌግራም");
        Add(t, "license.key_title", "Activation key", "የማግበሪያ ቁልፍ");
        Add(t, "license.key_hint", "Paste the key you received here", "የተቀበሉትን ቁልፍ እዚህ ይለጥፉ");
        Add(t, "license.activated", "Activated: {0} license, valid until {1}.", "ተግብሯል፦ {0} ፈቃድ፣ እስከ {1} የሚያገለግል።");
        Add(t, "license.activated_lifetime", "Activated: lifetime license. Thank you!", "ተግብሯል፦ የዕድሜ ልክ ፈቃድ። እናመሰግናለን!");
        Add(t, "license.copied_code", "Machine code copied.", "የኮምፒውተር ኮድ ተቀድቷል።");
        Add(t, "license.copied_email", "E-mail address copied.", "ኢሜይል አድራሻው ተቀድቷል።");
        Add(t, "license.mail_subject", "Activation key request - {0}", "የማግበሪያ ቁልፍ ጥያቄ - {0}");
        Add(t, "license.mail_body",
            "Hello,\n\nI would like an activation key for Mizan.\n\nOffer: {0}\nMachine code: {1}\nCompany: {2}\n\nThank you.",
            "ሰላም፣\n\nለMizan የማግበሪያ ቁልፍ እፈልጋለሁ።\n\nጥቅል፦ {0}\nየኮምፒውተር ኮድ፦ {1}\nድርጅት፦ {2}\n\nአመሰግናለሁ።");

        // --- settings: licence card and the Agent's trial
        Add(t, "settings.license_title", "License & free trial", "ፈቃድ እና ነጻ ሙከራ");
        Add(t, "license.enter_key", "Enter activation key", "የማግበሪያ ቁልፍ አስገባ");
        Add(t, "license.machine_code_short", "Machine code", "የኮምፒውተር ኮድ");
        Add(t, "license.trial_title", "Free trial (set by the Agent)", "ነጻ ሙከራ (በወኪሉ የሚወሰን)");
        Add(t, "license.trial_hours", "Trial hours", "የሙከራ ሰዓታት");
        Add(t, "license.trial_tickets", "Trial tickets", "የሙከራ ትኬቶች");
        Add(t, "license.trial_hint",
            "The trial ends when the hours are over or the tickets are used up, whichever comes first. 0 means no limit on that side; 0 and 0 means no trial.",
            "ሙከራው የሚያበቃው ሰዓቱ ሲያልቅ ወይም ትኬቶቹ ሲያልቁ ነው፣ ቀድሞ የደረሰው ያቆመዋል። 0 ማለት በዚያ በኩል ገደብ የለም ማለት ነው፤ 0 እና 0 ማለት ሙከራ የለም ማለት ነው።");
        Add(t, "license.restart_trial", "Restart trial", "ሙከራውን እንደገና ጀምር");
        Add(t, "license.trial_saved", "Trial settings saved.", "የሙከራ ቅንብር ተቀምጧል።");
        Add(t, "license.trial_restarted", "The free trial started again from now.", "ነጻ ሙከራው ከአሁን ጀምሮ እንደገና ተጀምሯል።");
        Add(t, "license.paid_features", "Paid features: batch receipts, receipt PDF, CSV and PDF reports, database backup, customers / materials / vehicles / places, serial monitoring and configuration, weighing fees by truck type.",
            "የሚከፈልባቸው አገልግሎቶች፦ የደረሰኞች ጅምላ ህትመት፣ የደረሰኝ PDF፣ የCSV እና PDF ሪፖርቶች፣ የውሂብ ቅጂ፣ ደንበኞች / ዕቃዎች / ተሽከርካሪዎች / ቦታዎች፣ የሲሪያል ክትትልና ማስተካከያ፣ በመኪና ዓይነት የሚሰላ የሚዛን ክፍያ።");

        // --- batch receipts (reports screen)
        Add(t, "history.batch_title", "Receipts in bulk", "ደረሰኞችን በጅምላ");
        Add(t, "history.batch_hint", "Tick receipts in the list, or use Select all (it follows the current search). Each receipt comes out once, without dealer / driver lines, two per A4 page with a wide gap to tear along.",
            "በዝርዝሩ ውስጥ ደረሰኞችን ምልክት ያድርጉ፣ ወይም ሁሉንም ምረጥ ይጠቀሙ (አሁን ያለውን ፍለጋ ይከተላል)። እያንዳንዱ ደረሰኝ አንድ ጊዜ ብቻ ይወጣል፣ የነጋዴ / የሹፌር መስመር የለውም፣ በአንድ A4 ወረቀት ሁለት ደረሰኝ ሲሆን በመካከል ለመቅደድ የሚመች ሰፊ ክፍተት አለ።");
        Add(t, "history.select_all", "Select all", "ሁሉንም ምረጥ");
        Add(t, "history.selected_count", "{0} receipt(s) selected", "{0} ደረሰኝ(ኞች) ተመርጠዋል");
        Add(t, "history.export_selected", "Export selected (PDF)", "የተመረጡትን ላክ (PDF)");
        Add(t, "history.print_selected", "Print selected", "የተመረጡትን አትም");
        Add(t, "history.clear_selection", "Clear", "አጽዳ");
        Add(t, "history.batch_saved", "{0} receipt(s) saved: {1}", "{0} ደረሰኝ(ኞች) ተቀምጠዋል፦ {1}");
        Add(t, "history.batch_printed", "{0} receipt(s) sent to the printer.", "{0} ደረሰኝ(ኞች) ወደ አታሚው ተልከዋል።");
        Add(t, "history.batch_limit", "Only the first {0} receipts of this search were selected. Narrow the search for the rest.", "ከዚህ ፍለጋ የመጀመሪያዎቹ {0} ደረሰኞች ብቻ ተመርጠዋል። ለቀሩት ፍለጋውን ያጥብቡ።");
        Add(t, "receipt.save_batch_pdf", "Save receipts as PDF", "ደረሰኞችን እንደ PDF አስቀምጥ");
        Add(t, "err.nothing_selected", "Tick at least one receipt first.", "መጀመሪያ ቢያንስ አንድ ደረሰኝ ይምረጡ።");
        Add(t, "err.batch_too_many", "You can export or print up to {0} receipts at once.", "በአንድ ጊዜ እስከ {0} ደረሰኞችን መላክ ወይም ማተም ይችላሉ።");

        // --- success animation (weighing screen)
        Add(t, "weigh.success_created", "Ticket {0} created", "ትኬት {0} ተፈጥሯል");
        Add(t, "weigh.success_created_detail", "{0} - 1st weight {1} kg", "{0} - 1ኛ ክብደት {1} ኪ.ግ");
        Add(t, "weigh.success_completed", "Ticket {0} completed", "ትኬት {0} ተጠናቋል");
        Add(t, "weigh.success_completed_detail", "{0} - net weight {1} kg", "{0} - የተጣራ ክብደት {1} ኪ.ግ");
    }
}
