using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Net;
using System.Web.Script.Serialization;
using System.Text;

namespace Glide {
public sealed class Step {
    public string Action, Text;
    public ControlRef Target;
    public override string ToString() {
        if (Target != null) return "Click " + Target;
        return Text == null ? Action : Action + " “" + Text + "”";
    }
}
public static class Commands {
    public static readonly Dictionary<string,string> Keys = new Dictionary<string,string> {
        {"copy","^c"}, {"select all","^a"}, {"undo","^z"}, {"redo","^y"},
        {"zoom in","^{ADD}"},{"zoom out","^{SUBTRACT}"},{"reset zoom","^0"},
        {"refresh","{F5}"},{"address bar","^l"},{"reopen tab","^+t"},
        {"bold","^b"},{"italic","^i"},{"paste","^v"},{"save","^s"},
        {"find","^f"}, {"next tab","^{TAB}"}, {"previous tab","^+{TAB}"},
        {"new tab","^t"}, {"back","%{LEFT}"}, {"forward","%{RIGHT}"},
        {"scroll down","{PGDN}"}, {"scroll up","{PGUP}"}, {"top","^{HOME}"},
        {"bottom","^{END}"}, {"enter","{ENTER}"}, {"tab","{TAB}"}, {"escape","{ESC}"}
    };
    public static List<Step> Parse(string line, List<ControlRef> controls) {
        line = line.Trim();
        if (line.Length == 0 || line.Length > 1000 || line.Any(char.IsControl))
            throw new ArgumentException("Use one line of 1–1000 characters.");
        var result = new List<Step>();
        while (true) {
            string lower = line.ToLowerInvariant();
            if (lower.StartsWith("type ") || lower.StartsWith("write ")) {
                result.Add(new Step {Action="Type", Text=line.Substring(line.IndexOf(' ')+1).TrimStart()});
                break; // Dictation always consumes the rest, even words like 'then enter'.
            }
            if (lower.StartsWith("click ") || lower.StartsWith("press button ")) {
                if (result.Count != 0) throw new ArgumentException("Review clicks separately after rescanning.");
                string name = line.Substring(lower.StartsWith("click ") ? 6 : 13).Trim();
                int id;
                ControlRef[] found = name.StartsWith("#") && int.TryParse(name.Substring(1), out id)
                    ? controls.Where(c=>c.Id==id).ToArray()
                    : controls.Where(c=>String.Equals(c.Name,name,StringComparison.OrdinalIgnoreCase)).ToArray();
                if (found.Length != 1) throw new ArgumentException("Scan the window and choose one control by number, e.g. click #2.");
                result.Add(new Step {Action="Click", Target=found[0]});
                break;
            }
            var split = Regex.Match(lower, @"\s+(?:and\s+)?then\s+");
            string key = split.Success ? lower.Substring(0,split.Index) : lower;
            key = Regex.Replace(key, @"^(please |press )+", "");
            if (!Keys.ContainsKey(key)) throw new ArgumentException("Unknown command. See Examples or ask a local model.");
            result.Add(new Step {Action=key});
            if (!split.Success) break;
            line = line.Substring(split.Index+split.Length);
        }
        if (result.Count > 6) throw new ArgumentException("Maximum six steps per review.");
        return result;
    }

    // Only explicitly requested translations leave the process. No screen context.
    public static string Translate(string instruction, string model) {
        if (!Regex.IsMatch(model, @"^[a-zA-Z0-9_./:-]{1,90}$") || model.EndsWith(":cloud"))
            throw new ArgumentException("Choose an installed local Ollama model.");
        var json = new JavaScriptSerializer { MaxJsonLength=65536 };
        var body = json.Serialize(new {
            model=model, stream=false, format="json",
            system="Translate to a single JSON object with string field command. Allowed commands: "
                + String.Join(", ",Keys.Keys) + ", click EXACT LABEL, type LITERAL TEXT. Join up to 6 shortcuts with ' then '. Click must stand alone. Type must be last. Return empty command if impossible.",
            prompt=instruction, options=new {temperature=0, num_predict=180}
        });
        var req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:11434/api/generate");
        req.Proxy=null; req.AllowAutoRedirect=false; req.Method="POST";
        req.Timeout=req.ReadWriteTimeout=30000; req.ContentType="application/json";
        var bytes=Encoding.UTF8.GetBytes(body);
        using (var s=req.GetRequestStream()) s.Write(bytes,0,bytes.Length);
        using (var res=req.GetResponse())
        using (var reader=new System.IO.StreamReader(res.GetResponseStream())) {
            var buffer=new char[65536];
            int count=reader.ReadBlock(buffer,0,buffer.Length);
            var data=json.Deserialize<Dictionary<string,object>>(new string(buffer,0,count));
            return json.Deserialize<Dictionary<string,string>>((string)data["response"])["command"] ?? "";
        }
    }
}
}
