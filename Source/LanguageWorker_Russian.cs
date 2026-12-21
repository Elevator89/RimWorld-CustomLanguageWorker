using System;
using System.Collections.Generic;
using Verse;

namespace CustomLanguageWorker
{
	public class LanguageWorker_Russian : LanguageWorker
	{
		public override int TotalNumCaseCount => 3;

		public override string ToTitleCase(string str)
		{
			return GenText.ToTitleCaseSmart(str);
		}

		public override string Pluralize(string str, Gender gender, int count = -1)
		{
			if (str.NullOrEmpty() || (count != -1 && count < 2))
			{
				return str;
			}
			if (!TryLookupPluralForm(str, gender, out var plural, count))
			{
				plural = PluralizeFallback(str, gender);
			}
			if (count == -1)
			{
				return plural;
			}
			if (TryLookUp("Case", str, 1, out var result) && TryLookUp("Case", plural, 1, out var result2))
			{
				return GetFormForNumber(count, str, result, result2);
			}
			return plural;
		}

		public override bool TryLookUp(string tableName, string keyOriginal, int index, out string? result, string? fullStringForReference = null)
		{
			Dictionary<string, string[]> lookupTable = LanguageDatabase.activeLanguage.WordInfo.GetLookupTable(tableName);
			if (lookupTable == null)
			{
				result = null;
				return false;
			}

			keyOriginal = keyOriginal.Trim();
			if (keyOriginal.NullOrEmpty())
			{
				if (DebugSettings.logTranslationLookupErrors)
					Log.Warning($"Tried to lookup an empty key in table '{tableName}'.");
				result = keyOriginal;
				return true;
			}

			string keyLower = keyOriginal.ToLower();
			try
			{
				// For "mace of steel (norm)" this method checks values 'mace of steel (norm)', 'mace of steel', 'mace of', 'mace'.
				// This is necessary to find a clean value in dictionary
				int indexOfSpace = keyOriginal.Length;

				while (indexOfSpace > 0)
				{
					string keyHead = keyLower.Substring(0, indexOfSpace);
					string keyTail = keyOriginal.Substring(indexOfSpace);

					if (lookupTable.TryGetValue(keyHead, out string[]? tuple))
					{
						if (index < 0 || tuple.Length <= index)
						{
							if (DebugSettings.logTranslationLookupErrors)
								Log.Warning($"Tried a lookup an out-of-bounds index '{index}' for key '{keyHead}' in table '{tableName}'.");
							result = keyOriginal;
							return true;
						}

						result = tuple[index] + keyTail;
						return true; // Success!
					}

					indexOfSpace = keyOriginal.LastIndexOf(' ', indexOfSpace - 1);
				}

				if (DebugSettings.logTranslationLookupErrors)
					Log.Warning($"Tried a lookup for key '{keyOriginal}' and its prefixes in table '{tableName}' - no matches found.");
				result = keyOriginal;
				return true;
			}
			catch (Exception ex)
			{
				Log.Error($"Exception while looking up in tableName: {tableName}, key: {keyOriginal}, index: {index}, fullStringForReference: {fullStringForReference}: {ex.Message}");
				result = keyOriginal;
				return true;
			}
		}

		private static string PluralizeFallback(string str, Gender gender)
		{
			char last = str[^1];
			char lastLower = char.ToLower(last);
			char prevLower = str.Length > 1 ? char.ToLower(str[^2]) : '\0';

			string? ending = (gender, lastLower) switch
			{
				(Gender.None, 'о') => "а",
				(Gender.None, 'е') => IsGutturalOrHushing(prevLower) || prevLower == 'ц' ? "а" : "я",
				(Gender.Female, 'а') => IsGutturalOrHushing(prevLower) ? "и" : "ы",
				(Gender.Female or Gender.Male, 'ь') => "и",
				(Gender.Female, 'я') or (Gender.Male, 'й') => "и",
				(Gender.Male, _) when IsConsonant(lastLower) => lastLower + (IsGutturalOrHushing(lastLower) ? "и" : "ы"),
				_ => null
			};

			if (ending == null)
				return str;
			return str[..^1] + (char.IsUpper(last) ? ending.ToUpper() : ending);
		}

		private static bool IsConsonant(char charLower) => "бвгджзклмнпрстфхцчшщ".Contains(charLower);
		private static bool IsGutturalOrHushing(char charLower) => "гкхжчшщ".Contains(charLower);
	}
}
