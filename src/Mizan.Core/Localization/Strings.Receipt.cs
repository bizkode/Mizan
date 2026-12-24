namespace Mizan.Core.Localization;

// Words printed on the receipt. The receipt itself is always printed in English by default (see Settings), but both
// languages are available.
public static partial class Strings
{
    static void AddReceipt(Dictionary<string, (string En, string Am)> t)
    {
        Add(t, "receipt.title", "Weighbridge Receipt", "የሚዛን ደረሰኝ");
        Add(t, "receipt.tel", "TEL:", "ስልክ፦");
        Add(t, "receipt.ticket_nr", "TICKET NR", "የትኬት ቁጥር");
        Add(t, "receipt.enter", "ENTER DATE-TIME", "የገባበት ቀን እና ሰዓት");
        Add(t, "receipt.exit", "EXIT DATE-TIME", "የወጣበት ቀን እና ሰዓት");
        Add(t, "receipt.plate", "LICENSE PLATE", "የታርጋ ቁጥር");
        Add(t, "receipt.trailer", "TRAILER PLATE", "የተጎታች ታርጋ");
        Add(t, "receipt.customer", "CUSTOMER", "ደንበኛ");
        Add(t, "receipt.material", "MATERIAL", "ዕቃ");
        Add(t, "receipt.from", "COMING FROM", "የመጣበት");
        Add(t, "receipt.to", "GOING TO", "የሚሄድበት");
        Add(t, "receipt.explanation", "EXPLANATION", "ማብራሪያ");
        Add(t, "receipt.operator", "OPERATOR", "ኦፕሬተር");
        Add(t, "receipt.weighing", "WEIGHING", "ክብደት");
        Add(t, "receipt.net", "NET WEIGHT", "የተጣራ ክብደት");
        Add(t, "receipt.dealer_copy", "-- DEALER COPY --", "-- የነጋዴ/ደላላ ግልባጭ --");
        Add(t, "receipt.driver_copy", "-- DRIVER COPY --", "-- የሹፌር ግልባጭ --");
    }
}
