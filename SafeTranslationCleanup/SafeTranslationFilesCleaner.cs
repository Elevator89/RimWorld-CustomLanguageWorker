using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Xml.Linq;
using LudeonTK;
using RimWorld;
using Verse;

namespace SafeTranslationCleanup
{
    public static class SafeTranslationFilesCleaner
    {
        private class PossibleDefInjection
        {
            public string suggestedPath;

            public string normalizedPath;

            public bool isCollection;

            public bool fullListTranslationAllowed;

            public string curValue;

            public IEnumerable<string> curValueCollection;

            public FieldInfo fieldInfo;

            public Def def;
        }

        [DebugAction("Translation", null, allowedGameStates = AllowedGameStates.Entry)]
        public static void SafeCleanupTranslationFiles()
        {
            LoadedLanguage curLang = LanguageDatabase.activeLanguage;
            IEnumerable<ModMetaData> activeModsInLoadOrder = ModsConfig.ActiveModsInLoadOrder;
            if (!activeModsInLoadOrder.Any((ModMetaData x) => x.IsCoreMod) || activeModsInLoadOrder.Any((ModMetaData x) => !x.Official))
            {
                Messages.Message("MessageDisableModsBeforeCleaningTranslationFiles".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return;
            }
            //if (LanguageDatabase.activeLanguage.AllDirectories.Any((Tuple<VirtualDirectory, ModContentPack, string> x) => x.Item1 is TarDirectory))
            //{
            //	Messages.Message("MessageUnpackBeforeCleaningTranslationFiles".Translate(), MessageTypeDefOf.RejectInput, historical: false);
            //	return;
            //}
            LongEventHandler.QueueLongEvent(delegate
            {
                if (curLang.anyKeyedReplacementsXmlParseError || curLang.anyDefInjectionsXmlParseError)
                {
                    string text = curLang.lastKeyedReplacementsXmlParseErrorInFile ?? curLang.lastDefInjectionsXmlParseErrorInFile;
                    Messages.Message("MessageCantCleanupTranslationFilesBeucaseOfXmlError".Translate(text), MessageTypeDefOf.RejectInput, historical: false);
                }
                else
                {
                    curLang.LoadData();
                    Dialog_MessageBox dialog_MessageBox = Dialog_MessageBox.CreateConfirmation("ConfirmCleanupTranslationFiles".Translate(curLang.FriendlyNameNative), delegate
                    {
                        LongEventHandler.QueueLongEvent(DoCleanupTranslationFiles, "CleaningTranslationFiles".Translate(), doAsynchronously: true, null);
                    }, destructive: true);
                    dialog_MessageBox.buttonAText = "ConfirmCleanupTranslationFiles_Confirm".Translate();
                    Find.WindowStack.Add(dialog_MessageBox);
                }
            }, null, doAsynchronously: false, null);
        }

        private static void DoCleanupTranslationFiles()
        {
            try
            {
                try
                {
                    CleanupKeyedTranslations();
                }
                catch (Exception ex)
                {
                    Log.Error("Could not cleanup keyed translations: " + ex);
                }
                try
                {
                    CleanupDefInjections();
                }
                catch (Exception ex2)
                {
                    Log.Error("Could not cleanup def-injections: " + ex2);
                }
                try
                {
                    CleanupBackstories();
                }
                catch (Exception ex3)
                {
                    Log.Error("Could not cleanup backstories: " + ex3);
                }
                string text = string.Join("\n", ModsConfig.ActiveModsInLoadOrder.Select((ModMetaData x) => TranslationFilesCleaner.GetLanguageFolderPath(LanguageDatabase.activeLanguage, x.RootDir.FullName)).ToArray());
                Messages.Message("MessageTranslationFilesCleanupDone".Translate(text), MessageTypeDefOf.TaskCompletion, historical: false);
            }
            catch (Exception ex4)
            {
                Log.Error("Could not cleanup translation files: " + ex4);
            }
        }

        private static void CleanupKeyedTranslations()
        {
            LoadedLanguage activeLanguage = LanguageDatabase.activeLanguage;
            LoadedLanguage english = LanguageDatabase.defaultLanguage;
            List<LoadedLanguage.KeyedReplacement> unusedLanguageKeyedReplacements = new List<LoadedLanguage.KeyedReplacement>();

            foreach (KeyValuePair<string, LoadedLanguage.KeyedReplacement> keyedReplacement in activeLanguage.keyedReplacements)
            {
                if (!keyedReplacement.Value.isPlaceholder && !english.HaveTextForKey(keyedReplacement.Key))
                {
                    unusedLanguageKeyedReplacements.Add(keyedReplacement.Value);
                }
            }

            HashSet<LoadedLanguage.KeyedReplacement> writtenUnusedKeyedTranslations = new HashSet<LoadedLanguage.KeyedReplacement>();
            foreach (ModMetaData item in ModsConfig.ActiveModsInLoadOrder)
            {
                string languageFolderPath = TranslationFilesCleaner.GetLanguageFolderPath(activeLanguage, item.RootDir.FullName);
                string languageCodeLinkedPath = Path.Combine(languageFolderPath, "CodeLinked");
                string languagKeyedPath = Path.Combine(languageFolderPath, "Keyed");

                DirectoryInfo languageKeyedDirectoryInfo = new DirectoryInfo(languageCodeLinkedPath);
                if (languageKeyedDirectoryInfo.Exists)
                {
                    if (!Directory.Exists(languagKeyedPath))
                    {
                        Directory.Move(languageCodeLinkedPath, languagKeyedPath);
                        Thread.Sleep(1000);
                        languageKeyedDirectoryInfo = new DirectoryInfo(languagKeyedPath);
                    }
                }
                else
                {
                    languageKeyedDirectoryInfo = new DirectoryInfo(languagKeyedPath);
                }

                DirectoryInfo englishKeyedDirectoryInfo = new DirectoryInfo(Path.Combine(TranslationFilesCleaner.GetLanguageFolderPath(english, item.RootDir.FullName), "Keyed"));
                if (!englishKeyedDirectoryInfo.Exists)
                {
                    if (item.IsCoreMod) Log.Error("English keyed translations folder doesn't exist.");
                    if (!languageKeyedDirectoryInfo.Exists) continue;
                }
                if (!languageKeyedDirectoryInfo.Exists)
                {
                    languageKeyedDirectoryInfo.Create();
                }

                Dictionary<string, string> prevCommentsMap = new Dictionary<string, string>();
                Dictionary<string, string> nextCommentsMap = new Dictionary<string, string>();

                if (activeLanguage != english)
                {
                    foreach (FileInfo languageXmlFileInfo in languageKeyedDirectoryInfo.GetFiles("*.xml", SearchOption.AllDirectories))
                    {
                        try
                        {
                            XDocument xDocument = XDocument.Load(languageXmlFileInfo.FullName, LoadOptions.PreserveWhitespace);
                            XElement? rootElement = xDocument.DescendantNodes().OfType<XElement>().FirstOrDefault();
                            if (rootElement != null)
                            {
                                // Copy english Keyed entries, add "EN:" comment and use current lang translation
                                XNode[] nodes = rootElement.DescendantNodes().ToArray();

                                for (int nodeIndex = 0; nodeIndex < nodes.Length; ++nodeIndex)
                                {
                                    if (nodes[nodeIndex] is XElement element)
                                    {
                                        if (TryFindPrevComment(nodes, nodeIndex - 1, out XComment? prevComment))
                                            prevCommentsMap[element.Name.LocalName] = prevComment!.Value;

                                        if (TryFindNextComment(nodes, nodeIndex + 1, out XComment? nextComment))
                                            nextCommentsMap[element.Name.LocalName] = nextComment!.Value;
                                    }
                                }
                            }

                            languageXmlFileInfo.Delete();
                        }
                        catch (Exception ex)
                        {
                            Log.Error("Could not delete " + languageXmlFileInfo.Name + ": " + ex);
                        }
                    }

                    foreach (FileInfo englishXmlFileInfo in englishKeyedDirectoryInfo.GetFiles("*.xml", SearchOption.AllDirectories))
                    {
                        try
                        {
                            string englishDirectoryPath = englishKeyedDirectoryInfo.FullName;
                            char directorySeparatorChar = Path.DirectorySeparatorChar;
                            string fileName = new Uri(englishDirectoryPath + directorySeparatorChar).MakeRelativeUri(new Uri(englishXmlFileInfo.FullName)).ToString();
                            string languageFilePath = Path.Combine(languageKeyedDirectoryInfo.FullName, fileName);
                            Directory.CreateDirectory(Path.GetDirectoryName(languageFilePath)!);
                            englishXmlFileInfo.CopyTo(languageFilePath);
                        }
                        catch (Exception ex2)
                        {
                            Log.Error("Could not copy " + englishXmlFileInfo.Name + ": " + ex2);
                        }
                    }
                }

                foreach (FileInfo languageXmlFileInfo in languageKeyedDirectoryInfo.GetFiles("*.xml", SearchOption.AllDirectories))
                {
                    try
                    {
                        XDocument xDocument = XDocument.Load(languageXmlFileInfo.FullName, LoadOptions.PreserveWhitespace);
                        XElement? rootElement = xDocument.DescendantNodes().OfType<XElement>().FirstOrDefault();
                        if (rootElement != null)
                        {
                            try
                            {
                                // Copy english Keyed entries, add "EN:" comment and use current lang translation
                                XElement[] children = rootElement.DescendantNodes().OfType<XElement>().ToArray();
                                foreach (XElement element in children)
                                {
                                    XNode[] elementNodes = element.DescendantNodes().ToArray();
                                    foreach (XNode elementNode in elementNodes)
                                    {
                                        try
                                        {
                                            if (elementNode is XText englishTextElement && !englishTextElement.Value.NullOrEmpty())
                                            {
                                                if (prevCommentsMap.TryGetValue(element.Name.LocalName, out string? prevComment))
                                                {
                                                    element.AddBeforeSelf(new XComment(SanitizeXComment(prevComment)));
                                                    element.AddBeforeSelf(Environment.NewLine);
                                                    element.AddBeforeSelf("  ");
                                                }

                                                string comment = " EN: " + englishTextElement.Value + " ";
                                                element.AddBeforeSelf(new XComment(SanitizeXComment(comment)));
                                                element.AddBeforeSelf(Environment.NewLine);
                                                element.AddBeforeSelf("  ");

                                                if (nextCommentsMap.TryGetValue(element.Name.LocalName, out string? nextComment))
                                                {
                                                    element.AddAfterSelf(new XComment(SanitizeXComment(nextComment)));
                                                    element.AddAfterSelf("  ");
                                                }
                                            }
                                        }
                                        catch (Exception ex3)
                                        {
                                            Log.Error("Could not add comment node in " + languageXmlFileInfo.Name + ": " + ex3);
                                        }
                                        elementNode.Remove();
                                    }
                                    try
                                    {
                                        if (activeLanguage.TryGetTextFromKey(element.Name.ToString(), out TaggedString translated))
                                        {
                                            if (!translated.NullOrEmpty())
                                            {
                                                element.Add(new XText(translated.Replace("\n", "\\n").RawText));
                                            }
                                        }
                                        else
                                        {
                                            element.Add(new XText("TODO"));
                                        }
                                    }
                                    catch (Exception ex4)
                                    {
                                        Log.Error("Could not add existing translation or placeholder in " + languageXmlFileInfo.Name + ": " + ex4);
                                    }
                                }

                                // Add unused entries to the same file
                                bool unusedCommentAdded = false;
                                foreach (LoadedLanguage.KeyedReplacement unusedLanguageKeyedReplacement in unusedLanguageKeyedReplacements)
                                {
                                    if (new Uri(languageXmlFileInfo.FullName).Equals(new Uri(unusedLanguageKeyedReplacement.fileSourceFullPath)))
                                    {
                                        if (!unusedCommentAdded)
                                        {
                                            rootElement.Add("  ");
                                            rootElement.Add(new XComment(" UNUSED "));
                                            rootElement.Add(Environment.NewLine);
                                            unusedCommentAdded = true;
                                        }
                                        XElement xElement3 = new XElement(unusedLanguageKeyedReplacement.key);
                                        if (unusedLanguageKeyedReplacement.isPlaceholder)
                                        {
                                            xElement3.Add(new XText("TODO"));
                                        }
                                        else if (!unusedLanguageKeyedReplacement.value.NullOrEmpty())
                                        {
                                            xElement3.Add(new XText(unusedLanguageKeyedReplacement.value.Replace("\n", "\\n")));
                                        }
                                        rootElement.Add("  ");
                                        rootElement.Add(xElement3);
                                        rootElement.Add(Environment.NewLine);
                                        writtenUnusedKeyedTranslations.Add(unusedLanguageKeyedReplacement);
                                    }
                                }
                                if (unusedCommentAdded)
                                {
                                    rootElement.Add(Environment.NewLine);
                                }
                            }
                            finally
                            {
                                SaveXMLDocumentWithProcessedNewlineTags(xDocument.Root!, languageXmlFileInfo.FullName);
                            }
                        }
                    }
                    catch (Exception ex5)
                    {
                        Log.Error("Could not process " + languageXmlFileInfo.Name + ": " + ex5);
                    }
                }
            }

            // Totally unused files
            foreach (IGrouping<string, LoadedLanguage.KeyedReplacement> repleacementsInFile in unusedLanguageKeyedReplacements.Except(writtenUnusedKeyedTranslations).GroupBy(x => x.fileSourceFullPath))
            {
                try
                {
                    if (File.Exists(repleacementsInFile.Key))
                    {
                        Log.Error("Could not save unused keyed translations to " + repleacementsInFile.Key + " because this file already exists.");
                        continue;
                    }
                    SaveXMLDocumentWithProcessedNewlineTags(new XDocument(new XElement("LanguageData", new XComment("NEWLINE"), new XComment(" UNUSED "), repleacementsInFile.Select(delegate (LoadedLanguage.KeyedReplacement x)
                    {
                        string textValue = (x.isPlaceholder ? "TODO" : x.value);
                        return new XElement(x.key, new XText(textValue.NullOrEmpty() ? "" : textValue.Replace("\n", "\\n")));
                    }), new XComment("NEWLINE"))), repleacementsInFile.Key);
                }
                catch (Exception ex6)
                {
                    Log.Error("Could not save unused keyed translations to " + repleacementsInFile.Key + ": " + ex6);
                }
            }
        }

        private static bool TryFindNextComment(XNode[] nodes, int indexStartFrom, out XComment? comment)
        {
            comment = null;
            while (indexStartFrom > 0)
            {
                if (nodes[indexStartFrom] is XComment foundComment)
                {
                    comment = foundComment;
                    return true;
                }
                if (nodes[indexStartFrom] is XElement prevElement)
                    return false;

                ++indexStartFrom;
            }
            return false;
        }

        private static bool TryFindPrevComment(XNode[] nodes, int indexStartFrom, out XComment? comment)
        {
            comment = null;
            while (indexStartFrom > 0)
            {
                if (nodes[indexStartFrom] is XComment foundComment && !foundComment.Value.StartsWith(" EN: "))
                {
                    comment = foundComment;
                    return true;
                }

                if (nodes[indexStartFrom] is XElement prevElement)
                    return false;

                --indexStartFrom;
            }
            return false;
        }

        private static void CleanupDefInjections()
        {
            foreach (ModMetaData item in ModsConfig.ActiveModsInLoadOrder)
            {
                string languageFolderPath = TranslationFilesCleaner.GetLanguageFolderPath(LanguageDatabase.activeLanguage, item.RootDir.FullName);
                string text = Path.Combine(languageFolderPath, "DefLinked");
                string text2 = Path.Combine(languageFolderPath, "DefInjected");
                DirectoryInfo directoryInfo = new DirectoryInfo(text);
                if (directoryInfo.Exists)
                {
                    if (!Directory.Exists(text2))
                    {
                        Directory.Move(text, text2);
                        Thread.Sleep(1000);
                        directoryInfo = new DirectoryInfo(text2);
                    }
                }
                else
                {
                    directoryInfo = new DirectoryInfo(text2);
                }
                if (!directoryInfo.Exists)
                {
                    directoryInfo.Create();
                }
                FileInfo[] files = directoryInfo.GetFiles("*.xml", SearchOption.AllDirectories);
                foreach (FileInfo fileInfo in files)
                {
                    try
                    {
                        fileInfo.Delete();
                    }
                    catch (Exception ex)
                    {
                        Log.Error("Could not delete " + fileInfo.Name + ": " + ex);
                    }
                }
                foreach (Type item2 in GenDefDatabase.AllDefTypesWithDatabases())
                {
                    try
                    {
                        CleanupDefInjectionsForDefType(item2, directoryInfo.FullName, item);
                    }
                    catch (Exception ex2)
                    {
                        Log.Error("Could not process def-injections for type " + item2.Name + ": " + ex2);
                    }
                }
            }
        }

        private static void CleanupDefInjectionsForDefType(Type defType, string defInjectionsFolderPath, ModMetaData mod)
        {
            LoadedLanguage activeLanguage = LanguageDatabase.activeLanguage;
            List<KeyValuePair<string, DefInjectionPackage.DefInjection>> list = (from x in activeLanguage.defInjections.Where((DefInjectionPackage x) => x.defType == defType).SelectMany((DefInjectionPackage x) => x.injections)
                                                                                 where !x.Value.isPlaceholder && x.Value.ModifiesDefFromModOrNullCore(mod, defType)
                                                                                 select x).ToList();
            Dictionary<string, DefInjectionPackage.DefInjection> dictionary = new Dictionary<string, DefInjectionPackage.DefInjection>();
            foreach (KeyValuePair<string, DefInjectionPackage.DefInjection> item2 in list)
            {
                if (!dictionary.ContainsKey(item2.Value.normalizedPath))
                {
                    dictionary.Add(item2.Value.normalizedPath, item2.Value);
                }
            }
            if (defType == typeof(BackstoryDef))
            {
                foreach (DefInjectionPackage.DefInjection legacyBackstoryTranslation in BackstoryTranslationUtility.GetLegacyBackstoryTranslations(activeLanguage.AllDirectories))
                {
                    if (!dictionary.ContainsKey(legacyBackstoryTranslation.path))
                    {
                        dictionary.Add(legacyBackstoryTranslation.path, legacyBackstoryTranslation);
                    }
                }
            }
            List<PossibleDefInjection> possibleDefInjections = new List<PossibleDefInjection>();
            DefInjectionUtility.ForEachPossibleDefInjection(defType, delegate (string suggestedPath, string normalizedPath, bool isCollection, string str, IEnumerable<string> collection, bool translationAllowed, bool fullListTranslationAllowed, FieldInfo fieldInfo, Def def)
            {
                if (translationAllowed)
                {
                    PossibleDefInjection item = new PossibleDefInjection
                    {
                        suggestedPath = suggestedPath,
                        normalizedPath = normalizedPath,
                        isCollection = isCollection,
                        fullListTranslationAllowed = fullListTranslationAllowed,
                        curValue = str,
                        curValueCollection = collection,
                        fieldInfo = fieldInfo,
                        def = def
                    };
                    possibleDefInjections.Add(item);
                }
            }, mod);
            if (!possibleDefInjections.Any() && !list.Any())
            {
                return;
            }
            List<KeyValuePair<string, DefInjectionPackage.DefInjection>> source = list.Where((KeyValuePair<string, DefInjectionPackage.DefInjection> x) => !x.Value.injected).ToList();
            foreach (string fileName in possibleDefInjections.Select((PossibleDefInjection x) => GetSourceFile(x.def)).Concat(source.Select((KeyValuePair<string, DefInjectionPackage.DefInjection> x) => x.Value.fileSource)).Distinct())
            {
                try
                {
                    XDocument xDocument = new XDocument();
                    bool flag = false;
                    try
                    {
                        XElement xElement = new XElement("LanguageData");
                        xDocument.Add(xElement);
                        xElement.Add(new XComment("NEWLINE"));
                        List<PossibleDefInjection> source2 = possibleDefInjections.Where((PossibleDefInjection x) => GetSourceFile(x.def) == fileName).ToList();
                        List<KeyValuePair<string, DefInjectionPackage.DefInjection>> source3 = source.Where((KeyValuePair<string, DefInjectionPackage.DefInjection> x) => x.Value.fileSource == fileName).ToList();
                        foreach (string defName in from x in source2.Select((PossibleDefInjection x) => x.def.defName).Concat(source3.Select((KeyValuePair<string, DefInjectionPackage.DefInjection> x) => x.Value.DefName)).Distinct()
                                                   orderby x
                                                   select x)
                        {
                            try
                            {
                                IEnumerable<PossibleDefInjection> enumerable = source2.Where((PossibleDefInjection x) => x.def.defName == defName);
                                IEnumerable<KeyValuePair<string, DefInjectionPackage.DefInjection>> enumerable2 = source3.Where((KeyValuePair<string, DefInjectionPackage.DefInjection> x) => x.Value.DefName == defName);
                                if (enumerable.Any())
                                {
                                    bool flag2 = false;
                                    foreach (PossibleDefInjection item3 in enumerable)
                                    {
                                        if (item3.isCollection)
                                        {
                                            IEnumerable<string>? englishList = GetEnglishList(item3.normalizedPath, item3.curValueCollection, dictionary);
                                            bool flag3 = false;
                                            if (englishList != null)
                                            {
                                                int num = 0;
                                                foreach (string item4 in englishList)
                                                {
                                                    _ = item4;
                                                    if (dictionary.ContainsKey(item3.normalizedPath + "." + num))
                                                    {
                                                        flag3 = true;
                                                        break;
                                                    }
                                                    num++;
                                                }
                                            }
                                            if (flag3 || !item3.fullListTranslationAllowed)
                                            {
                                                if (englishList == null)
                                                {
                                                    continue;
                                                }
                                                int num2 = -1;
                                                foreach (string item5 in englishList)
                                                {
                                                    num2++;
                                                    string text = item3.normalizedPath + "." + num2;
                                                    string text2 = item3.suggestedPath + "." + num2;
                                                    if (TKeySystem.TrySuggestTKeyPath(text, out string tKeyPath))
                                                    {
                                                        text2 = tKeyPath;
                                                    }
                                                    if (!dictionary.TryGetValue(text, out DefInjectionPackage.DefInjection? value))
                                                    {
                                                        value = null;
                                                    }
                                                    if (value == null && !DefInjectionUtility.ShouldCheckMissingInjection(item5, item3.fieldInfo, item3.def))
                                                    {
                                                        continue;
                                                    }
                                                    flag2 = true;
                                                    flag = true;
                                                    try
                                                    {
                                                        if (!item5.NullOrEmpty())
                                                        {
                                                            xElement.Add(new XComment(SanitizeXComment(" EN: " + item5.Replace("\n", "\\n") + " ")));
                                                        }
                                                    }
                                                    catch (Exception ex)
                                                    {
                                                        Log.Error("Could not add comment node in " + fileName + ": " + ex);
                                                    }
                                                    if (LanguageDatabase.activeLanguage == LanguageDatabase.defaultLanguage)
                                                    {
                                                        xElement.Add(new XElement(text2, item5));
                                                    }
                                                    else
                                                    {
                                                        xElement.Add(GetDefInjectableFieldNode(text2, value));
                                                    }
                                                }
                                                continue;
                                            }
                                            bool flag4 = false;
                                            if (englishList != null)
                                            {
                                                foreach (string item6 in englishList)
                                                {
                                                    if (DefInjectionUtility.ShouldCheckMissingInjection(item6, item3.fieldInfo, item3.def))
                                                    {
                                                        flag4 = true;
                                                        break;
                                                    }
                                                }
                                            }
                                            if (!dictionary.TryGetValue(item3.normalizedPath, out DefInjectionPackage.DefInjection? value2))
                                            {
                                                value2 = null;
                                            }
                                            if (value2 == null && !flag4)
                                            {
                                                continue;
                                            }
                                            flag2 = true;
                                            flag = true;
                                            try
                                            {
                                                string text3 = ListToLiNodesString(englishList);
                                                if (!text3.NullOrEmpty())
                                                {
                                                    xElement.Add(new XComment(SanitizeXComment(" EN:\n" + text3.Indented() + "\n  ")));
                                                }
                                            }
                                            catch (Exception ex2)
                                            {
                                                Log.Error("Could not add comment node in " + fileName + ": " + ex2);
                                            }
                                            if (LanguageDatabase.activeLanguage == LanguageDatabase.defaultLanguage)
                                            {
                                                xElement.Add(ListToXElement(englishList, item3.suggestedPath, value2!.fullListInjectionComments));
                                            }
                                            else
                                            {
                                                xElement.Add(GetDefInjectableFieldNode(item3.suggestedPath, value2));
                                            }
                                            continue;
                                        }
                                        if (!dictionary.TryGetValue(item3.normalizedPath, out DefInjectionPackage.DefInjection? value3))
                                        {
                                            value3 = null;
                                        }
                                        string text4 = ((value3 != null && value3.injected) ? value3.replacedString : item3.curValue);
                                        if (value3 == null && !DefInjectionUtility.ShouldCheckMissingInjection(text4, item3.fieldInfo, item3.def))
                                        {
                                            continue;
                                        }
                                        flag2 = true;
                                        flag = true;
                                        try
                                        {
                                            if (!text4.NullOrEmpty())
                                            {
                                                xElement.Add(new XComment(SanitizeXComment(" EN: " + text4.Replace("\n", "\\n") + " ")));
                                            }
                                        }
                                        catch (Exception ex3)
                                        {
                                            Log.Error("Could not add comment node in " + fileName + ": " + ex3);
                                        }
                                        if (LanguageDatabase.activeLanguage == LanguageDatabase.defaultLanguage)
                                        {
                                            xElement.Add(new XElement(item3.suggestedPath, text4));
                                        }
                                        else
                                        {
                                            xElement.Add(GetDefInjectableFieldNode(item3.suggestedPath, value3));
                                        }
                                    }
                                    if (flag2)
                                    {
                                        xElement.Add(new XComment("NEWLINE"));
                                    }
                                }
                                if (!enumerable2.Any())
                                {
                                    continue;
                                }
                                flag = true;
                                xElement.Add(new XComment(" UNUSED "));
                                foreach (KeyValuePair<string, DefInjectionPackage.DefInjection> item7 in enumerable2)
                                {
                                    xElement.Add(GetDefInjectableFieldNode(item7.Value.path, item7.Value));
                                }
                                xElement.Add(new XComment("NEWLINE"));
                            }
                            catch (Exception ex4)
                            {
                                Log.Error("Could not process def-injections for def " + defName + ": " + ex4);
                            }
                        }
                    }
                    finally
                    {
                        if (flag)
                        {
                            string text5 = Path.Combine(defInjectionsFolderPath, defType.Name);
                            Directory.CreateDirectory(text5);
                            SaveXMLDocumentWithProcessedNewlineTags(xDocument, Path.Combine(text5, fileName));
                        }
                    }
                }
                catch (Exception ex5)
                {
                    Log.Error("Could not process def-injections for file " + fileName + ": " + ex5);
                }
            }
        }

        private static void CleanupBackstories()
        {
            string activeLanguageCoreModFolderPath = GetActiveLanguageCoreModFolderPath();
            string text = Path.Combine(activeLanguageCoreModFolderPath, "Backstories");
            if (Directory.Exists(text))
            {
                string text2 = Path.Combine(activeLanguageCoreModFolderPath, "Backstories DELETE_ME");
                Directory.Move(text, text2);
                string text3 = Path.Combine(text, "Backstories.xml");
                string text4 = Path.Combine(text2, "Backstories.xml");
                Find.WindowStack.Add(new Dialog_MessageBox("RestartAfterImportingLegacyBackstoryTanslations".Translate(text3, text4), null, GenCommandLine.Restart));
            }
        }

        private static string GetActiveLanguageCoreModFolderPath()
        {
            ModContentPack modContentPack = LoadedModManager.RunningMods.First(x => x.IsCoreMod);
            return TranslationFilesCleaner.GetLanguageFolderPath(LanguageDatabase.activeLanguage, modContentPack.RootDir);
        }

        private static void SaveXMLDocumentWithProcessedNewlineTags(XNode doc, string path)
        {
            File.WriteAllText(path, "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n" + doc.ToString().Replace("<!--NEWLINE-->", "").Replace("&gt;", ">"), Encoding.UTF8);
        }

        private static string ListToLiNodesString(IEnumerable<string>? list)
        {
            if (list == null)
            {
                return "";
            }
            StringBuilder stringBuilder = new StringBuilder();
            foreach (string item in list)
            {
                stringBuilder.Append("<li>");
                if (!item.NullOrEmpty())
                {
                    stringBuilder.Append(item.Replace("\n", "\\n"));
                }
                stringBuilder.Append("</li>");
                stringBuilder.AppendLine();
            }
            return stringBuilder.ToString().TrimEndNewlines();
        }

        private static XElement ListToXElement(IEnumerable<string>? list, string name, List<Pair<int, string>> comments)
        {
            XElement xElement = new XElement(name);
            if (list != null)
            {
                int num = 0;
                foreach (string item in list)
                {
                    if (comments != null)
                    {
                        for (int i = 0; i < comments.Count; i++)
                        {
                            if (comments[i].First == num)
                            {
                                xElement.Add(new XComment(comments[i].Second));
                            }
                        }
                    }
                    XElement xElement2 = new XElement("li");
                    if (!item.NullOrEmpty())
                    {
                        xElement2.Add(new XText(item.Replace("\n", "\\n")));
                    }
                    xElement.Add(xElement2);
                    num++;
                }
                if (comments != null)
                {
                    for (int j = 0; j < comments.Count; j++)
                    {
                        if (comments[j].First == num)
                        {
                            xElement.Add(new XComment(comments[j].Second));
                        }
                    }
                }
            }
            return xElement;
        }

        private static string AppendXmlExtensionIfNotAlready(string fileName)
        {
            if (!fileName.ToLower().EndsWith(".xml"))
            {
                return fileName + ".xml";
            }
            return fileName;
        }

        private static string GetSourceFile(Def def)
        {
            if (!def.fileName.NullOrEmpty())
            {
                return AppendXmlExtensionIfNotAlready(def.fileName);
            }
            return "Unknown.xml";
        }

        private static IEnumerable<string>? GetEnglishList(string normalizedPath, IEnumerable<string> curValue, Dictionary<string, DefInjectionPackage.DefInjection> injectionsByNormalizedPath)
        {
            if (injectionsByNormalizedPath.TryGetValue(normalizedPath, out DefInjectionPackage.DefInjection? value) && value.injected)
            {
                return value.replacedList;
            }
            if (curValue == null)
            {
                return null;
            }
            List<string> list = curValue.ToList();
            if (LanguageDatabase.activeLanguage == LanguageDatabase.defaultLanguage)
            {
                return list;
            }
            for (int i = 0; i < list.Count; i++)
            {
                string key = normalizedPath + "." + i;
                if (injectionsByNormalizedPath.TryGetValue(key, out DefInjectionPackage.DefInjection? value2) && value2.injected)
                {
                    list[i] = value2.replacedString;
                }
            }
            return list;
        }

        private static XElement GetDefInjectableFieldNode(string suggestedPath, DefInjectionPackage.DefInjection? existingInjection)
        {
            if (existingInjection == null || existingInjection.isPlaceholder)
            {
                return new XElement(suggestedPath, new XText("TODO"));
            }
            if (existingInjection.IsFullListInjection)
            {
                return ListToXElement(existingInjection.fullListInjection, suggestedPath, existingInjection.fullListInjectionComments);
            }
            XElement xElement;
            if (!existingInjection.injection.NullOrEmpty())
            {
                if (existingInjection.suggestedPath.EndsWith(".slateRef") && ConvertHelper.IsXml(existingInjection.injection))
                {
                    try
                    {
                        xElement = XElement.Parse("<" + suggestedPath + ">" + existingInjection.injection + "</" + suggestedPath + ">");
                    }
                    catch (Exception ex)
                    {
                        Log.Warning("Could not parse XML: " + existingInjection.injection + ". Exception: " + ex);
                        xElement = new XElement(suggestedPath);
                        xElement.Add(existingInjection.injection);
                    }
                }
                else
                {
                    xElement = new XElement(suggestedPath);
                    xElement.Add(new XText(existingInjection.injection.Replace("\n", "\\n")));
                }
            }
            else
            {
                xElement = new XElement(suggestedPath);
            }
            return xElement;
        }

        private static string SanitizeXComment(string comment)
        {
            while (comment.Contains("-----"))
            {
                comment = comment.Replace("-----", "- - -");
            }
            while (comment.Contains("--"))
            {
                comment = comment.Replace("--", "- -");
            }
            return comment;
        }
    }


}
