using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;
namespace Glide {
public static class Language {
    public static string Quick(string english,string hindi,Preferences p) {
        if(Interrupt(english))return english;
        if(Interrupt(hindi))return hindi;
        // A bare tab in Hindi and "new tab" in English can be a clipped "agla tab".
        if(english=="new tab" && (hindi=="टैब" || hindi=="टेब"))return "";
        var hits=new List<string>();
        foreach(var raw in new[]{english,hindi}) {
            if(String.IsNullOrWhiteSpace(raw) || raw.Contains("[unk]") || !raw.Contains(" "))continue;
            string s=p.Resolve(raw);
            if(ScreenActions.Navigation(s) || ScreenActions.Insight(s) || s=="read this" || raw=="confirm action"){hits.Add(raw);continue;}
            if(Laptop.Known(s) || Regex.IsMatch(s,@"^(?:select all|scroll up|scroll down|new tab|next tab|previous tab|back|forward|address bar|reset zoom|top|bottom|repeat that|move left|move right|maximize|minimize|restore window|zoom in|zoom out|open (?:file explorer|youtube|github|notepad|calculator|google|gmail|maps|chatgpt))$"))
                hits.Add(raw);
        }
        return hits.Count==0 || (hits.Count==2 && p.Resolve(hits[0])!=p.Resolve(hits[1]))?"":hits[0];
    }
    public static string Recover(string original,string restricted,Preferences p) {
        if(String.IsNullOrWhiteSpace(restricted) || restricted.Contains("[unk]") || Known(p.Resolve(original)))return original;
        string text=restricted.Trim();
        if(!Regex.IsMatch(text,@"^(?:(?:भाई )?(?:गिट हब|यूट्यूब|नोटपैड|गूगल|कैलकुलेटर) खोलो|(?:ऊपर|नीचे) (?:स्क्रॉल|स्क्रोल) करो|नया टैब खोलो|अगला टैब|पिछला टैब|open notepad|select all|scroll down|scroll up|next tab|previous tab)$"))return original;
        return Known(p.Resolve(text))?text:original;
    }
    public static bool Interrupt(string raw) {
        return Regex.IsMatch(raw??"",@"^(?:stop|cancel|stop listening|रुको|बस|रुक जाओ|ruk jao|bas)[.!।]?$",RegexOptions.IgnoreCase);
    }
    public static bool Known(string s) {
        if(String.IsNullOrWhiteSpace(s))return false;
        if(Laptop.Known(s) || ScreenActions.Navigation(s) || ScreenActions.Insight(s))return true;
        if(LiveCommands.Web(s)!=null || Commands.Keys.ContainsKey(s))return true;
        if(Regex.IsMatch(s,@"^(?:confirm|cancel|stop|no|open notepad|open file explorer|open calculator|move right|move left|restore window|maximize|minimize|click this|repeat that|second one|first one|read this|show buttons|hey glide)$"))return true;
        try {Commands.Parse(s,new List<ControlRef>());return true;}catch(ArgumentException){return false;}
    }
    public static string Choose(string english,string hindi,Preferences p) {
        english=english??"";
        if(Interrupt(english))return english;
        if(!String.IsNullOrWhiteSpace(hindi) && (Interrupt(hindi) ||
            (Regex.IsMatch(hindi,@"(?:खोलो|खोल दो|खोलें)$") && Known(p.Resolve(hindi)))))return hindi;
        if(Known(p.Resolve(english)))return english;
        if(!String.IsNullOrWhiteSpace(hindi)) {
            if(Interrupt(hindi) || Known(p.Resolve(hindi)))return hindi;
            if(Regex.IsMatch(hindi,@"(?:खोल|खोलो|ख़ोलो|खोलें|खुला|खोल दो)$")) {
                var m=Regex.Match(english,@"^(?:hey glide )?(youtube|you tube|github|git hub|google|notepad|note pad|calculator|gmail|chat g p t|chat gpt)\b");
                if(m.Success)return m.Value+" kholo";
            }
        }
        return english;
    }
    public static string Localize(string input) {
        string s=Regex.Replace(input,@"^(?:भाई|भैया|bhai|yaar|अरे|प्लीज|please|ज़रा|जरा|zara|यार)[, ]+","",RegexOptions.IgnoreCase);
        s=Regex.Replace(s,@"[ ,]+(?:please|bhai|yaar|भाई|यार|ना)$","",RegexOptions.IgnoreCase);
        if(Regex.IsMatch(s,@"^(?:टाइप करो|लिखो|टाइप|likho|type karo) "))
            return Regex.Replace(s,@"^(?:टाइप करो|लिखो|टाइप|likho|type karo) ","type ");
        s=Regex.Replace(s,@"^(?:ओपन|ओपेन) ","open ");
        s=Regex.Replace(s,@"^(?:सेलेक्ट|सिलेक्ट|select) (?:ऑल|आल|all)(?: करो| karo)?$","select all");
        s=Regex.Replace(s,@"^(?:स्क्रॉल|स्क्रोल|scroll) (?:डाउन|down)(?: करो| karo)?$","scroll down");
        s=Regex.Replace(s,@"^(?:स्क्रॉल|स्क्रोल|scroll) (?:अप|up)(?: करो| karo)?$","scroll up");
        s=Regex.Replace(s,@"^(?:नेक्स्ट|next) (?:टैब|टेब|tab)$","next tab");
        s=Regex.Replace(s,@"^(?:प्रिवियस|previous) (?:टैब|टेब|tab)$","previous tab");
        s=Regex.Replace(s,@"^(?:न्यू|new) (?:टैब|टेब|tab)$","new tab");
        s=Regex.Replace(s,@"^(?:open|खोलो) (?:नोटपैड|नोट पैड|note pad|notepad)$","open notepad");
        s=Regex.Replace(s,@"^(?:ओपन|open) (?:कैलकुलेटर|calculator)$","open calculator");
        s=Regex.Replace(s,@"^(?:पिछला|pichla|agla|अगला) (?:tab|टैब|टेब) (?:पर जाओ|pe jao|par jao)$",m=>m.Value.StartsWith("अगला")||m.Value.StartsWith("agla")?"next tab":"previous tab");
        if(Regex.IsMatch(s,@"^(?:stop|cancel|रुको|बस|रुक जाओ|ruk jao|bas|बस करो)$"))return s=="cancel"?"cancel":"stop";
        if(Regex.IsMatch(s,@"^(?:हां|हाँ|confirm karo|कन्फर्म|कर दो)$"))return "confirm";
        if(Regex.IsMatch(s,@"^(?:नहीं|मत करो|रहने दो|nahi|rehne do)$"))return "cancel";
        if(Regex.IsMatch(s,@"^(?:इसे खोलो|इस पर क्लिक करो|ispe click karo|open this|click here|click this|click on this)$"))return "click this";
        if(Regex.IsMatch(s,@"^(?:second one|दूसरा वाला|doosra wala|dusra wala|the second one|दूसरे वाले पर क्लिक करो)$"))return "second one";
        if(Regex.IsMatch(s,@"^(?:पहला वाला|pehla wala|the first one)$"))return "first one";
        if(Regex.IsMatch(s,@"^(?:repeat that|do it again|फिर से|dobara|दोबारा)$"))return "repeat that";
        if(Regex.IsMatch(s,@"^(?:read this|यह पढ़ो|ye padho|read screen)$"))return "read this";
        s=Regex.Replace(s,@"(?<!\S)(?:खोलो|खोल दो|खोलें|खोल|खोलिए|ख़ोलो|खोलना|khol do|kholna|kholo)(?!\S)","kholo");
        s=Regex.Replace(s,@"(?<!\S)(?:कर दीजिए|करना|कर दो|करें|kar do|kardo)(?!\S)","karo");
        s=Regex.Replace(s,@"(?<!\S)(?:यूट्यूब|यू ट्यूब|यूटुब|यूटूब|you tube)(?!\S)","youtube");
        s=Regex.Replace(s,@"(?<!\S)(?:गिट हब|गिटहब|git hub)(?!\S)","github");
        s=Regex.Replace(s,@"(?<!\S)(?:नोट पैड|नोटपैड|note pad)(?!\S)","notepad");
        s=Regex.Replace(s,@"(?<!\S)(?:चैट जीपीटी|चैट जी पी टी|chat g p t)(?!\S)","chatgpt");
        s=Regex.Replace(s,@"(?<!\S)(?:नीचे|नीचे की तरफ|niche|neechay)(?!\S)","neeche");
        s=Regex.Replace(s,@"(?<!\S)(?:ऊपर|उपर|ooper)(?!\S)","upar");
        s=Regex.Replace(s,@"(?<!\S)(?:स्क्रोल|स्क्रॉल|स्क्राल)(?!\S)","scroll");
        s=Regex.Replace(s,@"^(?:थोड़ा|थोड़ा|thoda|एक बार|ek baar) ","");
        s=Regex.Replace(s,@"^(?:नया|नए|नयी|नई|naya|nayi) (?:टैब|टेब|टेप|tab)(?: kholo)?$","new tab");
        s=Regex.Replace(s,@"^(?:अगला|agla) (?:टैब|टेब|tab|teeb|taib)(?: kholo)?$","next tab");
        s=Regex.Replace(s,@"^(?:पिछला|pichla) (?:टैब|टेब|tab|teeb|taib)(?: kholo)?$","previous tab");
        s=Regex.Replace(s,@"^(?:पीछे जाओ|वापस जाओ|wapas jao)$","back");
        s=Regex.Replace(s,@"^(?:आगे जाओ|aage jao)$","forward");
        s=Regex.Replace(s,@"^(?:zoom|ज़ूम|जूम) (?:in|इन|बढ़ाओ)(?: करो| karo)?$","zoom in");
        s=Regex.Replace(s,@"^(?:zoom|ज़ूम|जूम) (?:out|आउट|घटाओ)(?: करो| karo)?$","zoom out");
        s=Regex.Replace(s,@"^(youtube|github|google|गूगल) (?:खोलकर|kholo aur|kholo और|pe|पर|par|में|mein) (.+?) (?:search|सर्च|ढूंढो)(?: करो| karo)?$","search $1 for $2");
        return s;
    }
}
}
