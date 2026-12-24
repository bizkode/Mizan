namespace Mizan.Core.Localization;

// Words used by the ticket table, CSV export and PDF report (also by the History screen).
public static partial class Strings
{
    static void AddReports(Dictionary<string, (string En, string Am)> t)
    {
        // --- status / type / role / source words
        Add(t, "status.open", "Open", "ክፍት");
        Add(t, "status.completed", "Completed", "የተጠናቀቀ");
        Add(t, "status.voided", "Voided", "የተሰረዘ");
        Add(t, "type.inbound", "Inbound", "ገቢ");
        Add(t, "type.outbound", "Outbound", "ወጪ");
        Add(t, "role.agent", "Agent", "ወኪል");
        Add(t, "role.superadmin", "Super administrator", "ዋና አስተዳዳሪ");
        Add(t, "role.admin", "Administrator", "አስተዳዳሪ");
        Add(t, "role.operator", "Operator", "ኦፕሬተር");
        Add(t, "source.scale", "Scale", "ሚዛን");
        Add(t, "source.manual", "Manual", "በእጅ");

        // --- table / CSV column titles
        Add(t, "col.ticket_nr", "Ticket Nr", "የትኬት ቁጥር");
        Add(t, "col.ticket_nr_short", "Nr", "ቁጥር");
        Add(t, "col.status", "Status", "ሁኔታ");
        Add(t, "col.type", "Type", "ዓይነት");
        Add(t, "col.plate", "License Plate", "የታርጋ ቁጥር");
        Add(t, "col.trailer", "Trailer Plate", "የተጎታች ታርጋ");
        Add(t, "col.customer", "Customer", "ደንበኛ");
        Add(t, "col.material", "Material", "ዕቃ");
        Add(t, "col.from", "Coming From", "የመጣበት");
        Add(t, "col.to", "Going To", "የሚሄድበት");
        Add(t, "col.enter", "Enter Date-Time", "የገባበት ቀን እና ሰዓት");
        Add(t, "col.exit", "Exit Date-Time", "የወጣበት ቀን እና ሰዓት");
        Add(t, "col.date", "Date", "ቀን");
        Add(t, "col.weight1", "1st Weight (kg)", "1ኛ ክብደት (ኪ.ግ)");
        Add(t, "col.weight1_short", "1st (kg)", "1ኛ (ኪ.ግ)");
        Add(t, "col.weight2", "2nd Weight (kg)", "2ኛ ክብደት (ኪ.ግ)");
        Add(t, "col.weight2_short", "2nd (kg)", "2ኛ (ኪ.ግ)");
        Add(t, "col.source1", "1st Weight Source", "የ1ኛ ክብደት ምንጭ");
        Add(t, "col.source2", "2nd Weight Source", "የ2ኛ ክብደት ምንጭ");
        Add(t, "col.net", "Net (kg)", "የተጣራ (ኪ.ግ)");
        Add(t, "col.fee", "Weighing Fee (ETB)", "የሚዛን ክፍያ (ብር)");
        Add(t, "col.operator", "Operator", "ኦፕሬተር");
        Add(t, "col.operator1", "1st Weighing Operator", "የ1ኛ ክብደት ኦፕሬተር");
        Add(t, "col.operator2", "2nd Weighing Operator", "የ2ኛ ክብደት ኦፕሬተር");
        Add(t, "col.alibi1", "1st Alibi No.", "የ1ኛ አሊባይ ቁጥር");
        Add(t, "col.alibi2", "2nd Alibi No.", "የ2ኛ አሊባይ ቁጥር");
        Add(t, "report.detail_first", "1st weighing", "1ኛ ክብደት");
        Add(t, "report.detail_second", "2nd weighing", "2ኛ ክብደት");
        Add(t, "col.explanation", "Explanation", "ማብራሪያ");
        Add(t, "col.mode", "Entry", "አስገባብ");

        // --- PDF report
        Add(t, "report.title", "Weighing Report", "የሚዛን ሪፖርት");
        Add(t, "report.scope_all", "Scope: all tickets", "ወሰን፦ ሁሉም ትኬቶች");
        Add(t, "report.scope_search", "Scope: search results only", "ወሰን፦ የፍለጋ ውጤቶች ብቻ");
        Add(t, "report.generated", "Generated:", "የተዘጋጀው፦");
        Add(t, "report.page_of", "Page {0} of {1}", "ገጽ {0} ከ{1}");
        Add(t, "report.materials", "Net weight by material (completed tickets)", "በዕቃ የተጣራ ክብደት (የተጠናቀቁ ትኬቶች)");
        Add(t, "report.others", "Others", "ሌሎች");
        Add(t, "report.tickets_short", "tickets", "ትኬቶች");
        Add(t, "report.tickets", "Tickets", "ትኬቶች");
        Add(t, "report.no_tickets", "No tickets match.", "ምንም የተገኘ ትኬት የለም።");
        Add(t, "report.total_completed", "Total net weight (completed tickets)", "ጠቅላላ የተጣራ ክብደት (የተጠናቀቁ ትኬቶች)");
        Add(t, "report.criteria.ticket", "Ticket: {0}", "ትኬት፦ {0}");
        Add(t, "report.criteria.plate", "License plate: {0}", "የታርጋ ቁጥር፦ {0}");
        Add(t, "report.criteria.customer", "Customer: {0}", "ደንበኛ፦ {0}");
        Add(t, "report.criteria.material", "Material: {0}", "ዕቃ፦ {0}");
        Add(t, "report.criteria.status", "Status: {0}", "ሁኔታ፦ {0}");
        Add(t, "report.criteria.period", "Period: {0} - {1}", "ጊዜ፦ {0} - {1}");
        Add(t, "report.criteria.from", "From {0}", "ከ{0} ጀምሮ");
        Add(t, "report.criteria.to", "Until {0}", "እስከ {0}");
        Add(t, "kpi.tickets", "Tickets", "ትኬቶች");
        Add(t, "kpi.completed", "Completed", "የተጠናቀቁ");
        Add(t, "kpi.voided", "Voided", "የተሰረዙ");
        Add(t, "kpi.open", "Open", "ክፍት");
        Add(t, "kpi.net_total", "Total net weight", "ጠቅላላ የተጣራ ክብደት");
        Add(t, "kpi.inbound", "Inbound net", "ገቢ (የተጣራ)");
        Add(t, "kpi.outbound", "Outbound net", "ወጪ (የተጣራ)");
        Add(t, "kpi.fees", "Weighing fees (ETB)", "የሚዛን ክፍያዎች (ብር)");
    }
}
