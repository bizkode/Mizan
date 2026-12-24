namespace Mizan.Core.Localization;

// Messages raised by business rules (BusinessRuleException). {0}, {1} are filled by the rule that raised it.
public static partial class Strings
{
    static void AddErrors(Dictionary<string, (string En, string Am)> t)
    {
        // --- sign in / accounts
        Add(t, "err.sign_in_first", "Please sign in first.", "እባክዎ መጀመሪያ ይግቡ።");
        Add(t, "err.login_failed", "Wrong user name or password.", "የተጠቃሚ ስም ወይም የይለፍ ቃል ትክክል አይደለም።");
        Add(t, "err.login_locked", "Too many failed attempts. Try again in {0} seconds.", "ብዙ ጊዜ ተሳስተዋል። ከ{0} ሰከንድ በኋላ እንደገና ይሞክሩ።");
        Add(t, "err.account_disabled", "This account is disabled. Ask an administrator.", "ይህ መለያ ታግዷል። አስተዳዳሪውን ያነጋግሩ።");
        Add(t, "err.setup_already_done", "Setup is already finished. Please sign in.", "ቅንብሩ ቀድሞ ተጠናቅቋል። እባክዎ ይግቡ።");
        Add(t, "err.fullname_required", "Enter the full name.", "ሙሉ ስም ያስገቡ።");
        Add(t, "err.username_required", "Enter a user name.", "የተጠቃሚ ስም ያስገቡ።");
        Add(t, "err.username_spaces", "The user name cannot contain spaces.", "የተጠቃሚ ስም ባዶ ቦታ (space) መያዝ የለበትም።");
        Add(t, "err.username_exists", "The user name '{0}' is already taken.", "የተጠቃሚ ስም '{0}' ቀድሞ ተይዟል።");
        Add(t, "err.password_short", "The password must be at least {0} characters.", "የይለፍ ቃል ቢያንስ {0} ፊደላት ወይም ቁጥሮች መሆን አለበት።");
        Add(t, "err.password_mismatch", "The two passwords are not the same.", "ሁለቱ የይለፍ ቃሎች አንድ አይደሉም።");
        Add(t, "err.password_wrong", "The current password is wrong.", "አሁን ያለው የይለፍ ቃል ትክክል አይደለም።");
        Add(t, "err.user_not_found", "User not found.", "ተጠቃሚው አልተገኘም።");
        Add(t, "err.role_invalid", "Choose a role for the account.", "ለመለያው ሚና ይምረጡ።");
        Add(t, "err.role_not_allowed", "You cannot create this kind of account. The Agent creates Super-Admins, a Super-Admin creates Admins, an Admin creates operators.", "ይህን የመለያ ዓይነት መፍጠር አይችሉም። ወኪል ዋና አስተዳዳሪዎችን፣ ዋና አስተዳዳሪ አስተዳዳሪዎችን፣ አስተዳዳሪ ኦፕሬተሮችን ይፈጥራል።");
        Add(t, "err.user_not_allowed", "You are not allowed to change this account.", "ይህን መለያ መቀየር አይፈቀድልዎትም።");
        Add(t, "err.super_admin_required", "Only a Super-Admin or the Agent can do this.", "ይህን ማድረግ የሚችሉት ዋና አስተዳዳሪ ወይም ወኪል ብቻ ናቸው።");
        Add(t, "err.logo_invalid", "The picture could not be read. Choose a JPG or PNG file.", "ስዕሉ ሊነበብ አልቻለም። JPG ወይም PNG ፋይል ይምረጡ።");
        Add(t, "err.logo_too_big", "The logo is too big. Choose a smaller picture.", "አርማው በጣም ትልቅ ነው። አነስ ያለ ስዕል ይምረጡ።");
        Add(t, "err.admin_required", "Only an administrator can do this.", "ይህን ማድረግ የሚችለው አስተዳዳሪ ብቻ ነው።");
        Add(t, "err.last_admin_demote", "There must be at least one administrator. This account cannot become an operator.", "ቢያንስ አንድ አስተዳዳሪ መኖር አለበት። ይህ መለያ ወደ ኦፕሬተር ሊቀየር አይችልም።");
        Add(t, "err.last_admin_disable", "The last active administrator cannot be disabled.", "የመጨረሻው ንቁ አስተዳዳሪ ሊታገድ አይችልም።");
        Add(t, "err.cannot_disable_self", "You cannot disable your own account.", "የራስዎን መለያ ማገድ አይችሉም።");

        // --- licence and activation
        Add(t, "err.feature_locked", "This feature is locked. Enter an activation key to unlock it.", "ይህ አገልግሎት ተቆልፏል። ለመክፈት የማግበሪያ ቁልፍ ያስገቡ።");
        Add(t, "err.key_invalid", "This is not a valid activation key. Check it for typing mistakes or paste it again.", "ይህ ትክክለኛ የማግበሪያ ቁልፍ አይደለም። የተሳሳተ ፊደል ካለ ያረጋግጡ ወይም እንደገና ይለጥፉ።");
        Add(t, "err.key_wrong_machine", "This key was made for a different computer. Send your machine code again to get a key for this one.", "ይህ ቁልፍ ለሌላ ኮምፒውተር የተሰራ ነው። ለዚህ ኮምፒውተር ቁልፍ ለማግኘት የኮምፒውተር ኮዱን እንደገና ይላኩ።");
        Add(t, "err.key_expired", "This key has already expired (it ended on {0}).", "ይህ ቁልፍ ጊዜው አልፎበታል (በ{0} አብቅቷል)።");
        Add(t, "err.key_not_newer", "A key that lasts longer is already installed. This one would not add anything.", "ከዚህ የሚረዝም ቁልፍ ቀድሞ ተጭኗል። ይህ ምንም አይጨምርም።");
        Add(t, "err.agent_required", "Only the Agent can do this.", "ይህን ማድረግ የሚችለው ወኪል ብቻ ነው።");
        Add(t, "err.trial_range", "Enter whole numbers: hours from 0 to {0}, tickets from 0 to {1}.", "ሙሉ ቁጥሮች ያስገቡ፦ ሰዓታት ከ0 እስከ {0}፣ ትኬቶች ከ0 እስከ {1}።");

        // --- company and master data
        Add(t, "err.company_name_required", "Enter the company name.", "የድርጅቱን ስም ያስገቡ።");
        Add(t, "err.company_location_required", "Enter the company location.", "የድርጅቱን አድራሻ ያስገቡ።");
        Add(t, "err.company_phone_required", "Enter at least one phone number.", "ቢያንስ አንድ ስልክ ቁጥር ያስገቡ።");
        Add(t, "err.fee_negative", "The weighing fee cannot be negative.", "የሚዛን ክፍያ ከዜሮ በታች መሆን አይችልም።");
        Add(t, "err.first_ticket_invalid", "The first ticket number must be a whole number, 1 or more.", "የመጀመሪያው የትኬት ቁጥር 1 ወይም ከዚያ በላይ ሙሉ ቁጥር መሆን አለበት።");
        Add(t, "err.customer_name_required", "Enter the customer name.", "የደንበኛውን ስም ያስገቡ።");
        Add(t, "err.customer_exists", "A customer named '{0}' already exists.", "'{0}' የሚባል ደንበኛ ቀድሞ አለ።");
        Add(t, "err.material_name_required", "Enter the material name.", "የዕቃውን ስም ያስገቡ።");
        Add(t, "err.material_exists", "A material named '{0}' already exists.", "'{0}' የሚባል ዕቃ ቀድሞ አለ።");
        Add(t, "err.plate_required", "Enter the license plate.", "የታርጋ ቁጥር ያስገቡ።");
        Add(t, "err.vehicle_exists", "The vehicle '{0}' already exists.", "ተሽከርካሪ '{0}' ቀድሞ አለ።");
        Add(t, "err.vehicle_has_tickets", "This vehicle is used by {0} ticket(s) and cannot be deleted.", "ይህ ተሽከርካሪ በ{0} ትኬት(ቶች) ላይ ጥቅም ላይ ውሏል፤ መሰረዝ አይቻልም።");
        Add(t, "err.location_name_required", "Enter the place name.", "የቦታውን ስም ያስገቡ።");
        Add(t, "err.location_exists", "The place '{0}' already exists.", "ቦታ '{0}' ቀድሞ አለ።");
        Add(t, "err.location_has_tickets", "This place is used by {0} ticket(s) and cannot be deleted.", "ይህ ቦታ በ{0} ትኬት(ቶች) ላይ ጥቅም ላይ ውሏል፤ መሰረዝ አይቻልም።");
        Add(t, "err.customer_inactive", "The customer '{0}' is disabled. Choose another customer.", "ደንበኛ '{0}' ታግዷል። ሌላ ደንበኛ ይምረጡ።");
        Add(t, "err.material_inactive", "The material '{0}' is disabled. Choose another material.", "ዕቃ '{0}' ታግዷል። ሌላ ዕቃ ይምረጡ።");

        // --- weighing
        Add(t, "err.first_weight_invalid", "The first weight must be a number greater than 0 kg.", "የመጀመሪያው ክብደት ከ0 ኪ.ግ በላይ ቁጥር መሆን አለበት።");
        Add(t, "err.second_weight_invalid", "The second weight must be a number greater than 0 kg.", "ሁለተኛው ክብደት ከ0 ኪ.ግ በላይ ቁጥር መሆን አለበት።");
        Add(t, "err.combined_needs_manual", "Both weights can be saved together only in manual entry.", "ሁለቱንም ክብደቶች በአንድ ጊዜ ማስቀመጥ የሚቻለው በእጅ ማስገቢያ ብቻ ነው።");
        Add(t, "err.weights_equal", "The first and second weight are the same ({0} kg). The net weight would be zero.", "የመጀመሪያው እና ሁለተኛው ክብደት እኩል ናቸው ({0} ኪ.ግ)። የተጣራ ክብደቱ ዜሮ ይሆናል።");
        Add(t, "err.truck_inside", "The vehicle {0} is already inside (ticket {1}). Finish that ticket first.", "ተሽከርካሪ {0} ቀድሞ ውስጥ ነው (ትኬት {1})። መጀመሪያ ያንን ትኬት ያጠናቅቁ።");
        Add(t, "err.customer_required", "The customer name cannot be empty.", "የደንበኛ ስም ባዶ መሆን አይችልም።");
        Add(t, "err.material_required", "The material cannot be empty.", "ዕቃ ባዶ መሆን አይችልም።");
        Add(t, "err.ticket_not_found", "Ticket not found.", "ትኬቱ አልተገኘም።");
        Add(t, "err.ticket_not_open", "Ticket {0} is not open (status: {1}).", "ትኬት {0} ክፍት አይደለም (ሁኔታ፦ {1})።");
        Add(t, "err.ticket_update_failed", "The ticket could not be updated.", "ትኬቱን ማዘመን አልተቻለም።");
        Add(t, "err.ticket_changed", "Ticket {0} was changed by someone else. Refresh and try again.", "ትኬት {0} በሌላ ሰው ተቀይሯል። ገጹን አድሰው እንደገና ይሞክሩ።");
        Add(t, "err.ticket_voided_edit", "A voided ticket cannot be edited.", "የተሰረዘ ትኬት ማስተካከል አይቻልም።");
        Add(t, "err.admin_required_completed_edit", "Only an administrator can edit a completed ticket.", "የተጠናቀቀ ትኬት ማስተካከል የሚችለው አስተዳዳሪ ብቻ ነው።");
        Add(t, "err.admin_required_completed_void", "Only an administrator can void a completed ticket.", "የተጠናቀቀ ትኬት መሰረዝ የሚችለው አስተዳዳሪ ብቻ ነው።");
        Add(t, "err.void_reason_required", "Enter the reason for voiding the ticket.", "ትኬቱን የሰረዙበትን ምክንያት ያስገቡ።");
        Add(t, "err.ticket_already_voided", "Ticket {0} is already voided.", "ትኬት {0} ቀድሞ ተሰርዟል።");
        Add(t, "err.ticket_void_failed", "The ticket could not be voided.", "ትኬቱን መሰረዝ አልተቻለም።");
        Add(t, "err.receipt_needs_completed", "A receipt can be printed only for a completed ticket (status: {0}).", "ደረሰኝ መታተም የሚችለው ለተጠናቀቀ ትኬት ብቻ ነው (ሁኔታ፦ {0})።");
    }
}
