namespace Mizan.Core.Localization;

// The Reports screen (ticket search, totals, corrections, exports).
public static partial class Strings
{
    static void AddHistory(Dictionary<string, (string En, string Am)> t)
    {
        Add(t, "history.title", "Reports", "ሪፖርቶች");
        Add(t, "history.filters", "Search", "ፍለጋ");
        Add(t, "history.ticket_nr", "Ticket number", "የትኬት ቁጥር");
        Add(t, "history.plate", "License plate", "የታርጋ ቁጥር");
        Add(t, "history.customer", "Customer", "ደንበኛ");
        Add(t, "history.material", "Material", "ዕቃ");
        Add(t, "history.status", "Status", "ሁኔታ");
        Add(t, "history.from", "From date", "ከቀን");
        Add(t, "history.to", "To date", "እስከ ቀን");
        Add(t, "history.clear", "Clear", "አጽዳ");
        Add(t, "history.today", "Today", "ዛሬ");
        Add(t, "history.week", "This week", "በዚህ ሳምንት");
        Add(t, "history.month", "This month", "በዚህ ወር");
        Add(t, "history.all", "All", "ሁሉም");
        Add(t, "history.found", "{0} ticket(s) found", "{0} ትኬት(ቶች) ተገኝተዋል");
        Add(t, "history.showing_of", "Showing the newest {0} of {1} tickets. Narrow the search, or export to get all of them.", "ከ{1} ትኬቶች መካከል አዲሶቹ {0} ይታያሉ። ፍለጋውን ያጥቡ፣ ወይም ሁሉንም ለማግኘት ይላኩ።");
        Add(t, "history.detail_title", "Ticket {0}", "ትኬት {0}");
        Add(t, "history.select_hint", "Select a ticket to see its details.", "ዝርዝሩን ለማየት ትኬት ይምረጡ።");
        Add(t, "history.edit_title", "Correct details", "ዝርዝር አስተካክል");
        Add(t, "history.edit_hint", "The weights, the ticket number and the times can never be changed.", "ክብደቶቹ፣ የትኬት ቁጥሩ እና ሰዓቶቹ ፈጽሞ ሊቀየሩ አይችሉም።");
        Add(t, "history.save_changes", "Save changes", "ለውጦችን አስቀምጥ");
        Add(t, "history.saved", "The changes were saved.", "ለውጦቹ ተቀምጠዋል።");
        Add(t, "history.print", "Print receipt", "ደረሰኝ አትም");
        Add(t, "history.receipt_pdf", "Receipt as PDF", "ደረሰኝ እንደ PDF");
        Add(t, "history.void", "Void ticket", "ትኬት ሰርዝ");

        Add(t, "export.title", "Export", "ወደ ውጭ ላክ");
        Add(t, "export.scope", "What to export", "ምን ይላክ");
        Add(t, "export.scope_search", "Search results only", "የፍለጋ ውጤቶች ብቻ");
        Add(t, "export.scope_all", "All tickets", "ሁሉም ትኬቶች");
        Add(t, "export.csv", "Export CSV", "CSV ላክ");
        Add(t, "export.pdf", "Export PDF report", "የPDF ሪፖርት ላክ");
        Add(t, "export.csv_title", "Save tickets as CSV", "ትኬቶችን እንደ CSV አስቀምጥ");
        Add(t, "export.pdf_title", "Save report as PDF", "ሪፖርቱን እንደ PDF አስቀምጥ");
        Add(t, "export.done", "Exported {0} ticket(s) to {1}", "{0} ትኬት(ቶች) ወደ {1} ተልከዋል");
        Add(t, "receipt.save_pdf", "Save receipt as PDF", "ደረሰኝን እንደ PDF አስቀምጥ");
    }
}
