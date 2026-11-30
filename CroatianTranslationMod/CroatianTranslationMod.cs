using HarmonyLib;
using OWML.ModHelper;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Xml;
using UnityEngine;

namespace CroatianTranslationMod
{
    public class CroatianTranslationMod : ModBehaviour
    {
        public static CroatianTranslationMod Instance;

        
        public static bool IsActive()
        {
            var t = TextTranslation.Get();
            return t != null && t.m_language == TextTranslation.Language.POLISH;
        }

        private void Awake()
        {
            Instance = this;
            Harmony.CreateAndPatchAll(Assembly.GetExecutingAssembly());
        }

        private void Start()
        {
            // Reload (just in case)
            if ( IsActive() )
            {
                TextTranslation.Get().SetLanguage(TextTranslation.Language.POLISH);
            }
                
        }
    }

    // change language label to Croatian in the options menu
    [HarmonyPatch(typeof(SettingsSave), nameof(SettingsSave.GetLanguageStrings))]
    public static class LanguageNamePatch
    {
        [HarmonyPostfix]
        public static void Postfix(ref string[] __result)
        {
            int i = (int)TextTranslation.Language.POLISH;
            if (__result != null && i < __result.Length)
            {
                __result[i] = "Hrvatski";
            }
                
        }
    }

    // Dynamic font for the options button (fixes missing letters)
    [HarmonyPatch(typeof(TextTranslation), nameof(TextTranslation.GetLanguageFont))]
    public static class LanguageFontPatch
    {
        [HarmonyPrefix]
        public static bool Prefix(ref Font __result)
        {
            if (TextTranslation.s_theTable == null) 
            {
                return true;
            } 

            __result = TextTranslation.GetFont(true);

            return false;
        }
    }

    // Dynamic font for ending text (fixes missing letters)
    [HarmonyPatch(typeof(GameOverController), nameof(GameOverController.SetupGameOverScreen))]
    public static class GameOverFontPatch
    {
        [HarmonyPostfix]
        public static void Postfix(GameOverController __instance)
        {
            if (CroatianTranslationMod.IsActive())
            {
                __instance._deathText.font = TextTranslation.GetFont(true);
            } 
                
        }
    }

    // Swap Polish table with Croatian XML.
    [HarmonyPatch(typeof(TextTranslation), nameof(TextTranslation.SetLanguage))]
    public static class SetLanguagePatch
    {
        [HarmonyPrefix]
        public static bool Prefix(TextTranslation.Language lang, TextTranslation __instance)
        {
            if (lang != TextTranslation.Language.POLISH)
            {
                return true;
            }

            try {
                __instance.m_language = lang;

                string path = Path.Combine( CroatianTranslationMod.Instance.ModHelper.Manifest.ModFolderPath, "assets", "Translation.xml" );

                var doc = new XmlDocument();
                doc.LoadXml(File.ReadAllText(path, Encoding.UTF8));

                var root = doc.SelectSingleNode("TranslationTable_XML");
                var xml = new TextTranslation.TranslationTable_XML();

                foreach (XmlNode n in root.SelectNodes("entry"))
                {
                    xml.table.Add( new TextTranslation.TranslationTableEntry( n.SelectSingleNode("key").InnerText.Trim(), n.SelectSingleNode("value").InnerText.Trim()));
                }
                  
                foreach (XmlNode n in root.SelectSingleNode("table_shipLog").SelectNodes("TranslationTableEntry"))
                {
                    xml.table_shipLog.Add(new TextTranslation.TranslationTableEntry( n.SelectSingleNode("key").InnerText, n.SelectSingleNode("value").InnerText));
                }
                   
                foreach (XmlNode n in root.SelectSingleNode("table_ui").SelectNodes("TranslationTableEntryUI"))
                {
                    xml.table_ui.Add(new TextTranslation.TranslationTableEntryUI(int.Parse( n.SelectSingleNode("key").InnerText), n.SelectSingleNode("value").InnerText));
                }   
                __instance.m_table = new TextTranslation.TranslationTable(xml);

                //refresh UI
                var evt = (MulticastDelegate)typeof(TextTranslation).GetField("OnLanguageChanged", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(__instance);
                evt?.DynamicInvoke();
            }
            catch (Exception ex)
            {
                CroatianTranslationMod.Instance.ModHelper.Console.WriteLine("[CROATIAN] Failed to load Translation.xml: " + ex, OWML.Common.MessageType.Error);
                return true; // fall back to the original Polish
            }
            return false;
        }
    }

    // Retry ignoring case and whitespace
    [HarmonyPatch(typeof(TextTranslation.TranslationTable), nameof(TextTranslation.TranslationTable.Get))]
    public static class TableGetFallbackPatch
    {
        private static Dictionary<string, string> index;
        private static object indexedTable;
        private static string Normalize(string s)
        {
            var sb = new StringBuilder(s.Length);
            bool pendingSpace = false;

            foreach (char c in s)
            {
                if (char.IsWhiteSpace(c))
                {
                    pendingSpace = sb.Length > 0;
                    continue;
                }

                if (pendingSpace)
                {
                    sb.Append(' ');
                    pendingSpace = false;
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        [HarmonyPostfix]
        public static void Postfix(TextTranslation.TranslationTable __instance, string key, ref string __result)
        {
            if (__result != null || key == null || __instance?.theTable == null) return;
            if (!CroatianTranslationMod.IsActive()) return;

            if (!ReferenceEquals(indexedTable, __instance))
            {
                index = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var e in __instance.theTable)
                {
                    index[Normalize(e.Key)] = e.Value;
                }
                    
                indexedTable = __instance;
            }

            if (index.TryGetValue(Normalize(key), out var text))
            {
                __result = text;
            }   
        }
    }
}