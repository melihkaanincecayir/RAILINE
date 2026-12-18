using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
namespace Railine
{
    [Serializable] public class LocalizationFile { public string code; public string displayName; public LocalizationEntry[] entries; }
    [Serializable] public class LocalizationEntry { public string key; public string value; }
    [Serializable] public class LocalizationLanguages { public LocalizationLanguage[] languages; }
    [Serializable] public class LocalizationLanguage { public string code; public string displayName; }
    public static class Localization
    {
        static readonly Dictionary<string,string> active = new Dictionary<string,string>(StringComparer.Ordinal);
        static readonly Dictionary<string,string> english = new Dictionary<string,string>(StringComparer.Ordinal);
        static readonly List<LocalizationLanguage> languages = new List<LocalizationLanguage>();
        static readonly List<KeyValuePair<string, string>> legacyReplacements = new List<KeyValuePair<string, string>>();
        static readonly Dictionary<char, List<KeyValuePair<string, string>>> legacyByFirstChar =
            new Dictionary<char, List<KeyValuePair<string, string>>>();
        static string current = "en"; static bool initialized, englishLoaded, registryLoaded;
        public static string CurrentLanguage { get { return current; } }
        public static IList<LocalizationLanguage> AvailableLanguages { get { LoadRegistry(); return languages.AsReadOnly(); } }
        public static void Initialize(string code)
        {
            LoadRegistry(); if(!englishLoaded){LoadPack("en",english);englishLoaded=true;}
            current=string.IsNullOrEmpty(code)?"en":code.Trim().ToLowerInvariant(); active.Clear();
            if(!LoadPack(current,active)){current="en";LoadPack("en",active);} initialized=true;
            BuildLegacyReplacements();
        }
        public static string Get(string key)
        {
            if(string.IsNullOrEmpty(key))return ""; if(!initialized)Initialize(current); string value;
            if(active.TryGetValue(key,out value))return value; if(english.TryGetValue(key,out value))return value; return key;
        }
        public static string Format(string key,params object[] args){return string.Format(System.Globalization.CultureInfo.CurrentCulture,Get(key),args);}
        static void BuildLegacyReplacements()
        {
            legacyReplacements.Clear();
            legacyByFirstChar.Clear();
            foreach (var pair in active)
                if (pair.Key.StartsWith("legacy.", StringComparison.Ordinal) && pair.Key.Length > 7)
                    legacyReplacements.Add(new KeyValuePair<string, string>(pair.Key.Substring(7), pair.Value));
            foreach (var pair in english)
                if (!active.ContainsKey(pair.Key) && pair.Key.StartsWith("legacy.", StringComparison.Ordinal) && pair.Key.Length > 7)
                    legacyReplacements.Add(new KeyValuePair<string, string>(pair.Key.Substring(7), pair.Value));

            // Türkçe seçildiğinde, daha önce İngilizce oluşturulmuş olay/bildirim metinlerini de geri çevir.
            if (current == "tr")
                foreach (var pair in english)
                    if (pair.Key.StartsWith("legacy.", StringComparison.Ordinal) && pair.Key.Length > 7 &&
                        !string.IsNullOrEmpty(pair.Value) && pair.Value != pair.Key.Substring(7))
                        legacyReplacements.Add(new KeyValuePair<string, string>(pair.Value, pair.Key.Substring(7)));

            legacyReplacements.Sort((a, b) => b.Key.Length.CompareTo(a.Key.Length));
            foreach (var pair in legacyReplacements)
            {
                List<KeyValuePair<string, string>> group;
                if (!legacyByFirstChar.TryGetValue(pair.Key[0], out group))
                {
                    group = new List<KeyValuePair<string, string>>();
                    legacyByFirstChar[pair.Key[0]] = group;
                }
                group.Add(pair);
            }
        }

        public static string TranslateLegacy(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            if (!initialized) Initialize(current);

            StringBuilder output = null;
            int copiedUntil = 0, i = 0;
            while (i < text.Length)
            {
                List<KeyValuePair<string, string>> candidates;
                bool matched = false;
                if (legacyByFirstChar.TryGetValue(text[i], out candidates))
                {
                    foreach (var pair in candidates)
                    {
                        string key = pair.Key;
                        if (i + key.Length > text.Length ||
                            string.CompareOrdinal(text, i, key, 0, key.Length) != 0) continue;
                        if (output == null) output = new StringBuilder(text.Length + 16);
                        output.Append(text, copiedUntil, i - copiedUntil);
                        output.Append(pair.Value);
                        i += key.Length;
                        copiedUntil = i;
                        matched = true;
                        break;
                    }
                }
                if (!matched) i++;
            }
            if (output == null) return text;
            output.Append(text, copiedUntil, text.Length - copiedUntil);
            return output.ToString();
        }

        static void LoadRegistry()
        {
            if(registryLoaded)return;registryLoaded=true;TextAsset asset=Resources.Load<TextAsset>("Localization/languages");
            if(asset!=null)try{var data=JsonUtility.FromJson<LocalizationLanguages>(asset.text);if(data!=null&&data.languages!=null)foreach(var x in data.languages)if(x!=null&&!string.IsNullOrEmpty(x.code)&&!languages.Exists(y=>y.code==x.code))languages.Add(x);}catch(Exception ex){Debug.LogWarning(ex.Message);}
            if(!languages.Exists(x=>x.code=="en"))languages.Add(new LocalizationLanguage{code="en",displayName="English"});
        }
        static bool LoadPack(string code,Dictionary<string,string> target)
        {
            TextAsset asset=Resources.Load<TextAsset>("Localization/"+code);if(asset==null)return false;
            try{var data=JsonUtility.FromJson<LocalizationFile>(asset.text);if(data==null||data.entries==null)return false;foreach(var x in data.entries)if(x!=null&&!string.IsNullOrEmpty(x.key))target[x.key]=x.value??"";return true;}catch(Exception ex){Debug.LogError(ex.Message);return false;}
        }
    }
}