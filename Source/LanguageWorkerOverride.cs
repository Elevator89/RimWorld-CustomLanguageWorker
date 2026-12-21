using Verse;
using System.Reflection;
using System;

namespace CustomLanguageWorker
{
	[StaticConstructorOnStartup]
	public static class LanguageWorkerOverride
	{
		static LanguageWorkerOverride()
		{
			const string LanguageWorkerFieldName = "workerInt";

			Type loadedLanguageType = typeof(LoadedLanguage);
			BindingFlags bindFlags = BindingFlags.Instance | BindingFlags.NonPublic;
			FieldInfo? field = loadedLanguageType.GetField(LanguageWorkerFieldName, bindFlags);

			if(field == null)
			{
				Log.Error($"LoadedLanguage class does not content ${LanguageWorkerFieldName} field");
				return;
			}

			// Reset the cached lanuage worker, so it could be reinitialized in LoadedLanguage.Worker property getter
			field.SetValue(LanguageDatabase.activeLanguage, null);

			LanguageDatabase.activeLanguage.info.languageWorkerClass = typeof(LanguageWorker_Russian);
			Log.Message($"LanguageWorkerClass successfully overriden to {nameof(CustomLanguageWorker.LanguageWorker_Russian)}");
		}
	}
}
