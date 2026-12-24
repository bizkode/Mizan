namespace Mizan.Core.Localization;

public static partial class Strings
{
    /// <summary>Truck types and their fees, the activity log screen, and the sentences of the log.</summary>
    static void AddFees(Dictionary<string, (string En, string Am)> t)
    {
        // ---- truck types
        Add(t, "truck.none", "-", "-");
        Add(t, "truck.isuzu", "Isuzu", "ኢሱዙ");
        Add(t, "truck.isuzu_fsr", "Isuzu FSR", "ኢሱዙ ኤፍኤስአር");
        Add(t, "truck.container", "Container truck", "የኮንቴነር መኪና");
        Add(t, "truck.sino_trailer", "Sino truck with trailer", "ሲኖ መኪና ከተሳቢ ጋር");
        Add(t, "truck.other", "Other truck", "ሌላ መኪና");
        Add(t, "truck.isuzu_short", "Isuzu", "ኢሱዙ");
        Add(t, "truck.isuzu_fsr_short", "Isuzu FSR", "ኢሱዙ ኤፍኤስአር");
        Add(t, "truck.container_short", "Container", "ኮንቴነር");
        Add(t, "truck.sino_trailer_short", "Sino + trailer", "ሲኖ + ተሳቢ");
        Add(t, "truck.other_short", "Other", "ሌላ");

        // ---- weighing screen
        Add(t, "weigh.truck_type", "Truck type", "የመኪና ዓይነት");
        Add(t, "weigh.truck_fee", "Weighing fee: {0} ETB", "የሚዛን ክፍያ፦ {0} ብር");
        Add(t, "weigh.truck_fee_choose", "Pick the truck type to see its fee", "ክፍያውን ለማየት የመኪናውን ዓይነት ይምረጡ");
        Add(t, "col.truck", "Truck type", "የመኪና ዓይነት");

        // ---- errors
        Add(t, "err.truck_type_required", "Choose the truck type: it decides the weighing fee.", "የመኪናውን ዓይነት ይምረጡ፤ የሚዛን ክፍያውን ይወስናል።");
        Add(t, "err.truck_type_invalid", "That is not a known truck type.", "ይህ የታወቀ የመኪና ዓይነት አይደለም።");
        Add(t, "err.fee_too_big", "A fee cannot be more than {0} ETB.", "ክፍያ ከ{0} ብር መብለጥ አይችልም።");
        Add(t, "err.superadmin_required", "Only a Super-Admin or the Agent can open the activity log.", "የእንቅስቃሴ መዝገቡን መክፈት የሚችሉት ዋና አስተዳዳሪ ወይም ወኪል ብቻ ናቸው።");

        // ---- fees tab (master data)
        Add(t, "master.fees", "Fees", "ክፍያዎች");
        Add(t, "master.fees_title", "Weighing fee by truck type (ETB)", "የሚዛን ክፍያ በመኪና ዓይነት (ብር)");
        Add(t, "master.fees_hint",
            "Every completed ticket is charged the fee of its truck type. A new fee applies from the next completed ticket; tickets already completed keep the fee they were charged. Fees are not printed on receipts.",
            "እያንዳንዱ የተጠናቀቀ ትኬት የመኪናው ዓይነት ክፍያ ይከፈልበታል። አዲስ ክፍያ ከሚቀጥለው የተጠናቀቀ ትኬት ጀምሮ ይሠራል፤ ቀድሞ የተጠናቀቁ ትኬቶች የተከፈለባቸውን ክፍያ ይዘው ይቆያሉ። ክፍያዎች በደረሰኝ ላይ አይታተሙም።");
        Add(t, "master.fees_other_hint", "Trucks without an icon pay this fee.", "አዶ የሌላቸው መኪናዎች ይህን ክፍያ ይከፍላሉ።");
        Add(t, "master.fees_locked_hint",
            "Different fees for different truck types need an activation key. Until then every ticket pays the standard fee (Other truck), which you can still change here.",
            "ለተለያዩ የመኪና ዓይነቶች የተለያየ ክፍያ ለማዘጋጀት የማግበሪያ ቁልፍ ያስፈልጋል። እስከዚያ ድረስ ሁሉም ትኬቶች መደበኛውን ክፍያ (ሌላ መኪና) ይከፍላሉ፤ እሱን እዚህ መቀየር ይችላሉ።");

        // ---- activity log screen
        Add(t, "nav.activity", "Activity log", "የእንቅስቃሴ መዝገብ");
        Add(t, "activity.hint", "What the administrators did, newest first. Nobody can change or delete these lines.", "አስተዳዳሪዎች ያደረጉት፣ አዲሱ መጀመሪያ። እነዚህን መስመሮች ማንም መቀየር ወይም መሰረዝ አይችልም።");
        Add(t, "activity.search", "Search (person, action, name)", "ፈልግ (ሰው፣ ድርጊት፣ ስም)");
        Add(t, "activity.from", "From", "ከ");
        Add(t, "activity.to", "To", "እስከ");
        Add(t, "activity.col_when", "When", "መቼ");
        Add(t, "activity.col_who", "Who", "ማን");
        Add(t, "activity.col_what", "What", "ምን");
        Add(t, "activity.found", "{0} entries", "{0} መዝገቦች");
        Add(t, "activity.showing_of", "Showing {0} of {1} entries", "ከ{1} መዝገቦች {0} ታይተዋል");
        Add(t, "activity.more", "Show older entries", "የቆዩትን አሳይ");
        Add(t, "activity.empty", "Nothing has been logged yet.", "እስካሁን የተመዘገበ ነገር የለም።");

        // ---- the sentences of the log ({0}, {1}, {2} are filled in from the stored line)
        Add(t, "log.signin", "Signed in", "ገብቷል");
        Add(t, "log.signin_failed", "A wrong password was typed for this account", "ለዚህ መለያ የተሳሳተ የይለፍ ቃል ተሞክሯል");
        Add(t, "log.password_changed", "Changed the own password", "የራሱን የይለፍ ቃል ቀይሯል");
        Add(t, "log.password_reset", "Set a new password for {0}", "ለ{0} አዲስ የይለፍ ቃል አስቀምጧል");
        Add(t, "log.agent_created", "The Agent account {0} was created", "የወኪል መለያ {0} ተፈጥሯል");
        Add(t, "log.user_created", "Created the {1} account {0}", "የ{1} መለያ {0} ፈጥሯል");
        Add(t, "log.user_updated", "Edited the account {0} ({1})", "መለያ {0} ({1}) አስተካክሏል");
        Add(t, "log.user_enabled", "Enabled the account {0}", "መለያ {0} አንቅቷል");
        Add(t, "log.user_disabled", "Disabled the account {0}", "መለያ {0} አግዷል");
        Add(t, "log.customer_created", "Added the customer {0}", "ደንበኛ {0} ጨምሯል");
        Add(t, "log.customer_updated", "Edited the customer {0}", "ደንበኛ {0} አስተካክሏል");
        Add(t, "log.customer_enabled", "Enabled the customer {0}", "ደንበኛ {0} አንቅቷል");
        Add(t, "log.customer_disabled", "Disabled the customer {0}", "ደንበኛ {0} አግዷል");
        Add(t, "log.material_created", "Added the material {0}", "ዕቃ {0} ጨምሯል");
        Add(t, "log.material_updated", "Edited the material {0}", "ዕቃ {0} አስተካክሏል");
        Add(t, "log.material_enabled", "Enabled the material {0}", "ዕቃ {0} አንቅቷል");
        Add(t, "log.material_disabled", "Disabled the material {0}", "ዕቃ {0} አግዷል");
        Add(t, "log.vehicle_created", "Added the vehicle {0}", "ተሽከርካሪ {0} ጨምሯል");
        Add(t, "log.vehicle_updated", "Edited the vehicle {0}", "ተሽከርካሪ {0} አስተካክሏል");
        Add(t, "log.vehicle_deleted", "Deleted the vehicle {0}", "ተሽከርካሪ {0} ሰርዟል");
        Add(t, "log.location_created", "Added the place {0}", "ቦታ {0} ጨምሯል");
        Add(t, "log.location_renamed", "Renamed a place to {0}", "አንድ ቦታ ወደ {0} ሰይሟል");
        Add(t, "log.location_deleted", "Deleted the place {0}", "ቦታ {0} ሰርዟል");
        Add(t, "log.company_updated", "Changed the company details: {0}", "የድርጅት መረጃ ቀይሯል፦ {0}");
        Add(t, "log.fee_changed", "Changed the fee of {0} from {1} to {2} ETB", "የ{0} ክፍያን ከ{1} ወደ {2} ብር ቀይሯል");
        Add(t, "log.ticket_edited", "Edited the details of ticket {0}", "የትኬት {0} ዝርዝር አስተካክሏል");
        Add(t, "log.ticket_voided", "Voided ticket {0}: {1}", "ትኬት {0} ሰርዟል፦ {1}");
        Add(t, "log.settings_changed", "Changed the settings: {0}", "ቅንብሮችን ቀይሯል፦ {0}");
        Add(t, "log.backup_made", "Made a database backup", "የዳታቤዝ ቅጂ አስቀምጧል");
        Add(t, "log.export_csv", "Exported {0} ticket(s) to CSV", "{0} ትኬት(ቶች) ወደ CSV ልኳል");
        Add(t, "log.export_pdf", "Exported {0} ticket(s) as a PDF report", "{0} ትኬት(ቶች) በPDF ሪፖርት ልኳል");
        Add(t, "log.receipts_pdf", "Saved {0} receipt(s) as one PDF", "{0} ደረሰኝ(ኞች) በአንድ PDF አስቀምጧል");
        Add(t, "log.receipts_printed", "Printed {0} receipt(s)", "{0} ደረሰኝ(ኞች) አትሟል");
        Add(t, "log.field_serial", "serial port", "የሲሪያል ፖርት");
        Add(t, "log.field_printing", "printing", "ህትመት");
        Add(t, "log.field_monitor", "serial monitor", "የሲሪያል መከታተያ");
    }
}
