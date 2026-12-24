namespace Mizan.Core.Localization;

public static partial class Strings
{
    static void AddLogin(Dictionary<string, (string En, string Am)> t)
    {
        Add(t, "login.title", "Sign in", "ይግቡ");
        Add(t, "login.subtitle", "Enter your user name and password to continue.", "ለመቀጠል የተጠቃሚ ስምዎን እና የይለፍ ቃልዎን ያስገቡ።");
        Add(t, "login.setup_title", "Welcome - create the Agent account", "እንኳን ደህና መጡ - የወኪል መለያ ይፍጠሩ");
        Add(t, "login.setup_hint", "This is a new installation. Create the Agent account. The Agent then creates the Super-Admin in Master data, the Super-Admin creates Admins, and Admins create operators.", "ይህ አዲስ ጭነት ነው። የወኪል መለያ ይፍጠሩ። ወኪሉ በአጠቃላይ መረጃ ውስጥ ዋና አስተዳዳሪን ይፈጥራል፣ ዋና አስተዳዳሪው አስተዳዳሪዎችን፣ አስተዳዳሪዎች ደግሞ ኦፕሬተሮችን ይፈጥራሉ።");
        Add(t, "login.username", "User name", "የተጠቃሚ ስም");
        Add(t, "login.password", "Password", "የይለፍ ቃል");
        Add(t, "login.confirm", "Repeat password", "የይለፍ ቃሉን ይድገሙ");
        Add(t, "login.fullname", "Full name", "ሙሉ ስም");
        Add(t, "login.first_ticket", "First ticket number", "የመጀመሪያ የትኬት ቁጥር");
        Add(t, "login.first_ticket_hint", "The first ticket gets this number. It can not be changed after the first ticket is created.", "የመጀመሪያው ትኬት ይህን ቁጥር ይይዛል። የመጀመሪያው ትኬት ከተፈጠረ በኋላ መቀየር አይቻልም።");
        Add(t, "login.sign_in", "Sign in", "ግባ");
        Add(t, "login.upgrade_title", "Updated - create the Agent account", "ተሻሽሏል - የወኪል መለያ ይፍጠሩ");
        Add(t, "login.upgrade_hint",
            "This installation already has users and tickets, but no Agent yet. Create the Agent account now. The Agent creates the Super-Admins and sets the free trial. Existing users, tickets and numbering stay exactly as they are. The person who sells and supports the program should do this before the staff start using it.",
            "ይህ ጭነት ተጠቃሚዎችና ትኬቶች አሉት፣ ግን ገና ወኪል የለውም። የወኪሉን መለያ አሁን ይፍጠሩ። ወኪሉ ሱፐር-አድሚኖችን ይፈጥራል፣ ነጻ ሙከራውንም ያስተካክላል። ያሉት ተጠቃሚዎች፣ ትኬቶችና ቁጥሮች እንዳሉ ይቆያሉ። ፕሮግራሙን የሚሸጠውና የሚያገለግለው ሰው ሠራተኞች መጠቀም ከመጀመራቸው በፊት ይህን ያድርግ።");
        Add(t, "login.create_admin", "Create Agent account", "የወኪል መለያ ፍጠር");
        Add(t, "login.password_hint", "At least 4 characters", "ቢያንስ 4 ፊደላት ወይም ቁጥሮች");
    }
}
