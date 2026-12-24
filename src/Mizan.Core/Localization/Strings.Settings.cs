namespace Mizan.Core.Localization;

public static partial class Strings
{
    static void AddSettings(Dictionary<string, (string En, string Am)> t)
    {
        Add(t, "settings.title", "Settings", "ቅንብሮች");
        Add(t, "settings.section_serial", "COM port", "COM ወደብ");
        Add(t, "settings.section_reading", "Reading the weight", "ክብደቱን ማንበብ");
        Add(t, "settings.section_print", "Printing", "ማተም");
        Add(t, "settings.section_general", "Language and appearance", "ቋንቋ እና ገጽታ");
        Add(t, "settings.section_monitor", "Serial monitor", "የተከታታይ ወደብ መከታተያ");
        Add(t, "settings.section_data", "Data", "ዳታ");

        Add(t, "settings.port", "Port", "ወደብ");
        Add(t, "settings.port_auto", "Automatic", "አውቶማቲክ");
        Add(t, "settings.baud", "Baud rate", "የስርጭት ፍጥነት (Baud)");
        Add(t, "settings.databits", "Data bits", "የዳታ ቢቶች");
        Add(t, "settings.parity", "Parity", "ፓሪቲ");
        Add(t, "settings.stopbits", "Stop bits", "ስቶፕ ቢቶች");
        Add(t, "settings.flow", "Flow control", "የፍሰት መቆጣጠሪያ");
        Add(t, "settings.lines", "Control lines (DTR / RTS)", "የቁጥጥር መስመሮች (DTR / RTS)");
        Add(t, "settings.lines_hint", "Automatic tries DTR+RTS first, then DTR only, then both off - the original behaviour.", "'አውቶማቲክ' መጀመሪያ DTR+RTS ይሞክራል፣ ከዚያ DTR ብቻ፣ ከዚያ ሁለቱም ጠፍተው - እንደ ቀድሞው ነው።");
        Add(t, "settings.rescan", "Scan ports", "ወደቦችን ፈልግ");
        Add(t, "settings.defaults", "Standard settings (9600 8N1)", "መደበኛ ቅንብር (9600 8N1)");
        Add(t, "settings.apply_hint", "Every change is saved and applied as soon as you make it. When a line setting changes, the port is reopened with the new values.", "እያንዳንዱ ለውጥ እንዳደረጉት ወዲያውኑ ይቀመጣል ይተገበራልም። የመስመር ቅንብር ሲቀየር ወደቡ በአዲሱ ቅንብር እንደገና ይከፈታል።");

        Add(t, "settings.samples", "Same readings needed for STABLE", "ለ'የተረጋጋ' የሚያስፈልጉ እኩል ንባቦች");
        Add(t, "settings.hold", "...spread over at least (seconds)", "...ቢያንስ የሚፈጁት (ሰከንድ)");
        Add(t, "settings.signal", "No signal after (seconds)", "ሲግናል የሌለው ከ(ሰከንድ) በኋላ");
        Add(t, "settings.tolerance", "Tolerance (kg)", "የሚፈቀድ ልዩነት (ኪ.ግ)");
        Add(t, "settings.printkey", "The indicator's PRINT key captures the weight", "የሚዛኑ PRINT ቁልፍ ክብደቱን ይይዛል");
        Add(t, "settings.debounce", "Ignore repeated PRINT key within (seconds)", "ተደጋጋሚ PRINT ቁልፍን ችላ በል በ(ሰከንድ) ውስጥ");

        Add(t, "settings.print_mode", "Paper", "ወረቀት");
        Add(t, "settings.printer", "Printer", "ፕሪንተር");
        Add(t, "settings.printer_default", "Windows default printer", "የዊንዶውስ ነባሪ ፕሪንተር");
        Add(t, "settings.receipt_language", "Receipt language", "የደረሰኝ ቋንቋ");
        Add(t, "settings.print_after", "Print the receipt automatically after the 2nd weighing", "ከ2ኛ መመዘን በኋላ ደረሰኙን በራስ-ሰር አትም");
        Add(t, "settings.language", "Language", "ቋንቋ");
        Add(t, "settings.theme", "Theme", "ገጽታ");
        Add(t, "settings.monitor_hint", "The lines received from the indicator, as they arrive. Use this to check the cable and the settings.", "ከሚዛኑ የሚደርሱ መስመሮች ልክ እንደደረሱ። ገመዱን እና ቅንብሮቹን ለመፈተሽ ይጠቀሙ።");
        Add(t, "settings.monitor_empty", "Nothing received yet.", "እስካሁን ምንም አልደረሰም።");
        Add(t, "settings.clear", "Clear", "አጽዳ");
        Add(t, "settings.data_folder", "Data folder", "የዳታ አቃፊ");
        Add(t, "settings.open_folder", "Open folder", "አቃፊውን ክፈት");
        Add(t, "settings.backup", "Back up the database", "ዳታቤዙን ቅጂ አስቀምጥ");
        Add(t, "settings.backup_title", "Save a database backup", "የዳታቤዝ ቅጂ አስቀምጥ");
        Add(t, "settings.backup_done", "Backup saved to {0}", "ቅጂው ወደ {0} ተቀምጧል");
        Add(t, "settings.saved", "Saved and applied.", "ተቀምጧል እና ተተግብሯል።");
        Add(t, "settings.defaults_loaded", "Standard values restored and applied.", "መደበኛ እሴቶች ተመልሰው ተተግብረዋል።");
        Add(t, "settings.baud_invalid", "The baud rate must be a whole number between 110 and 3000000.", "የBaud ፍጥነት ከ110 እስከ 3000000 ሙሉ ቁጥር መሆን አለበት።");
        Add(t, "settings.samples_invalid", "The number of readings must be a whole number from 1 to 50.", "የንባቦች ብዛት ከ1 እስከ 50 ሙሉ ቁጥር መሆን አለበት።");
        Add(t, "settings.number_invalid", "One of the numbers is not valid or is out of range.", "ከቁጥሮቹ አንዱ ትክክል አይደለም ወይም ከተፈቀደው ክልል ውጭ ነው።");

        Add(t, "parity.none", "None", "ምንም");
        Add(t, "parity.odd", "Odd", "ኦድ");
        Add(t, "parity.even", "Even", "ኢቨን");
        Add(t, "parity.mark", "Mark", "ማርክ");
        Add(t, "parity.space", "Space", "ስፔስ");
        Add(t, "stop.one", "1", "1");
        Add(t, "stop.one_half", "1.5", "1.5");
        Add(t, "stop.two", "2", "2");
        Add(t, "flow.none", "None", "ምንም");
        Add(t, "flow.rts_cts", "Hardware (RTS/CTS)", "ሃርድዌር (RTS/CTS)");
        Add(t, "flow.dsr_dtr", "Hardware (DTR/DSR)", "ሃርድዌር (DTR/DSR)");
        Add(t, "flow.xon_xoff", "Software (XON/XOFF)", "ሶፍትዌር (XON/XOFF)");
        Add(t, "lines.auto", "Automatic (DTR+RTS, then fall back)", "አውቶማቲክ (DTR+RTS፣ ካልተሳካ ሌላ)");
        Add(t, "lines.dtr_rts", "DTR + RTS on", "DTR + RTS ክፍት");
        Add(t, "lines.dtr", "DTR on", "DTR ክፍት");
        Add(t, "lines.rts", "RTS on", "RTS ክፍት");
        Add(t, "lines.none", "Both off", "ሁለቱም ዝግ");
        Add(t, "print.a4", "A4 page (two copies)", "A4 ወረቀት (ሁለት ግልባጭ)");
        Add(t, "print.pos", "80 mm receipt roll (two slips)", "80ሚሜ የደረሰኝ ሮል (ሁለት ደረሰኝ)");
    }
}
