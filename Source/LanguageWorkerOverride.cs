using Verse;

namespace CustomLanguageWorker
{
	[StaticConstructorOnStartup]
	public static class LanguageWorkerOverride
	{
		static LanguageWorkerOverride()
		{
			LanguageDatabase.activeLanguage.info.languageWorkerClass = typeof(LanguageWorker_Russian);
			Log.Message($"LanguageWorkerClass successfully overriden to {nameof(LanguageWorker_Russian)}");
		}
	}
}
