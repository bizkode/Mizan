namespace Mizan.Core.Localization;

public static partial class Strings
{
    static void AddWeighing(Dictionary<string, (string En, string Am)> t)
    {
        Add(t, "weigh.title", "Weighing", "መመዘን");
        Add(t, "weigh.step_first", "1st weighing", "1ኛ መመዘን");
        Add(t, "weigh.step_second", "2nd weighing", "2ኛ መመዘን");
        Add(t, "weigh.ticket_details", "Ticket details", "የትኬት ዝርዝር");
        Add(t, "weigh.plate", "License plate", "የታርጋ ቁጥር");
        Add(t, "weigh.trailer", "Trailer plate", "የተጎታች ታርጋ");
        Add(t, "weigh.customer", "Customer", "ደንበኛ");
        Add(t, "weigh.material", "Material", "ዕቃ");
        Add(t, "weigh.from", "Coming from", "የመጣበት");
        Add(t, "weigh.to", "Going to", "የሚሄድበት");
        Add(t, "weigh.explanation", "Explanation", "ማብራሪያ");
        Add(t, "weigh.required_hint", "* Customer, material and truck type are required at the 2nd weighing (customer and material also in manual entry).", "* ደንበኛ፣ ዕቃ እና የመኪና ዓይነት በ2ኛ መመዘን ያስፈልጋሉ (ደንበኛ እና ዕቃ በእጅ ማስገባትም ጊዜ)።");
        Add(t, "weigh.mode_scale", "From the scale", "ከሚዛን");
        Add(t, "weigh.mode_manual", "Manual entry", "በእጅ ማስገባት");
        Add(t, "weigh.manual_first", "1st weight (kg)", "1ኛ ክብደት (ኪ.ግ)");
        Add(t, "weigh.manual_second", "2nd weight (kg)", "2ኛ ክብደት (ኪ.ግ)");
        Add(t, "weigh.manual_hint", "Type the weights. You can enter the 1st and the 2nd weight together. Each weight can be entered only once and is locked after saving.", "ክብደቶቹን ይጻፉ። 1ኛውን እና 2ኛውን ክብደት በአንድ ጊዜ ማስገባት ይችላሉ። እያንዳንዱ ክብደት አንድ ጊዜ ብቻ ይገባል፤ ከተቀመጠ በኋላ ይቆለፋል።");
        Add(t, "weigh.manual_hint_second", "The 1st weight is already saved and locked. Type the 2nd weight.", "1ኛው ክብደት ተቀምጦ ተቆልፏል። 2ኛውን ክብደት ይጻፉ።");
        Add(t, "weigh.save_manual", "Save manual entry", "በእጅ የገባውን አስቀምጥ");
        Add(t, "weigh.capture_first", "Capture 1st weight", "1ኛ ክብደት ያዝ");
        Add(t, "weigh.capture_second", "Capture 2nd weight", "2ኛ ክብደት ያዝ");
        Add(t, "weigh.clear", "Clear form", "ቅጹን አጽዳ");
        Add(t, "weigh.inside", "Trucks inside", "ውስጥ ያሉ ተሽከርካሪዎች");
        Add(t, "weigh.inside_empty", "No truck is inside.", "ውስጥ ምንም ተሽከርካሪ የለም።");
        Add(t, "weigh.void", "Void ticket", "ትኬት ሰርዝ");
        Add(t, "weigh.first_weight", "1st weight", "1ኛ ክብደት");
        Add(t, "weigh.second_weight", "2nd weight", "2ኛ ክብደት");
        Add(t, "weigh.net", "Net weight", "የተጣራ ክብደት");
        Add(t, "weigh.print_receipt", "Print receipt", "ደረሰኝ አትም");
        Add(t, "weigh.save_pdf", "Save as PDF", "እንደ PDF አስቀምጥ");
        Add(t, "weigh.operator", "Operator", "ኦፕሬተር");
        Add(t, "weigh.last_result", "Last completed ticket", "የመጨረሻው የተጠናቀቀ ትኬት");
        Add(t, "weigh.ticket_inside", "Ticket {0} is inside since {1}. This is its 2nd weighing.", "ትኬት {0} ከ{1} ጀምሮ ውስጥ ነው። ይህ 2ኛ መመዘኑ ነው።");
        Add(t, "weigh.first_saved", "Ticket {0} opened. 1st weight {1} kg saved.", "ትኬት {0} ተከፍቷል። 1ኛ ክብደት {1} ኪ.ግ ተቀምጧል።");
        Add(t, "weigh.completed", "Ticket {0} completed. Net weight {1} kg.", "ትኬት {0} ተጠናቋል። የተጣራ ክብደት {1} ኪ.ግ።");
        Add(t, "weigh.voided", "Ticket {0} was voided.", "ትኬት {0} ተሰርዟል።");
        Add(t, "weigh.printed", "The receipt of ticket {0} was sent to the printer.", "የትኬት {0} ደረሰኝ ወደ ፕሪንተር ተልኳል።");
        Add(t, "weigh.print_failed", "The receipt could not be printed: {0}", "ደረሰኙን ማተም አልተቻለም፦ {0}");
        Add(t, "weigh.result_title", "Ticket {0} completed", "ትኬት {0} ተጠናቋል");
        Add(t, "weigh.result_detail", "{0}  |  1st {1} kg  |  2nd {2} kg  |  {3}", "{0}  |  1ኛ {1} ኪ.ግ  |  2ኛ {2} ኪ.ግ  |  {3}");
        Add(t, "weigh.unit_kg", "kg", "ኪ.ግ");
    }

    static void AddLive(Dictionary<string, (string En, string Am)> t)
    {
        Add(t, "live.title", "Live weight", "አሁን ያለው ክብደት");
        Add(t, "live.stable", "STABLE", "የተረጋጋ");
        Add(t, "live.moving", "MOVING", "በመንቀሳቀስ ላይ");
        Add(t, "live.no_signal", "NO SIGNAL", "ሲግናል የለም");

        Add(t, "link.no_port", "No COM port found", "ምንም የCOM ወደብ አልተገኘም");
        Add(t, "link.listening", "{0} is open - waiting for the scale", "{0} ክፍት ነው - ሚዛኑን በመጠበቅ ላይ");
        Add(t, "link.receiving", "Connected ({0})", "ተገናኝቷል ({0})");
        Add(t, "link.silent", "{0} is open - no data from the scale", "{0} ክፍት ነው - ከሚዛኑ መረጃ አይመጣም");
        Add(t, "link.busy", "{0} is used by another program", "{0} በሌላ ፕሮግራም ጥቅም ላይ ነው");
        Add(t, "link.error", "Cannot open {0}", "{0} መክፈት አልተቻለም");

        // why a weight cannot be captured
        Add(t, "capture.no_signal", "No live weight from the scale. Check the COM connection.", "ከሚዛኑ ምንም ክብደት አይመጣም። የCOM ግንኙነቱን ያረጋግጡ።");
        Add(t, "capture.zero", "The scale shows 0 kg - there is nothing to capture.", "ሚዛኑ 0 ኪ.ግ ያሳያል - የሚያዝ ክብደት የለም።");
        Add(t, "capture.moving", "The weight is still moving. Wait for STABLE, then capture.", "ክብደቱ አሁንም እየተንቀሳቀሰ ነው። 'የተረጋጋ' እስኪል ይጠብቁ፣ ከዚያ ይያዙ።");
    }
}
