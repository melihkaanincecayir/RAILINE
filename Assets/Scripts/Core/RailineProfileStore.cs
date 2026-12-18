using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Railine
{
    // Tek dosyalı profil: şirket bilgileri ortak, eski ülke kayıtları kayıpsız biçimde korunur.
    // Şema v2, ortak dünya ağına geçiş için güvenli bir ara kayıt sürümüdür.
    [Serializable]
    public class RailineProfile
    {
        public int schemaVersion = 2;
        public string selectedCountry = "TR";
        public string language = "en";
        public int darkMode = 1;
        public string currency = "TL";
        public string[] unlockedCountries = new string[0];
        public double companyBalance;
        public List<RailineCountrySave> countries = new List<RailineCountrySave>();
    }

    [Serializable]
    public class RailineCountrySave
    {
        public string countryId;
        public SaveData data;
    }

    public static class RailineProfileStore
    {
        const string ProfileFile = "railine_profile_v1.json";
        const string TempFile = "railine_profile_v1.json.tmp";
        const string BackupFile = "railine_profile_v1.json.bak";
        const string BalanceFile = "railine_company_balance.dat";
        const string SelectedKey = "railine-selected-country-v1";
        const string UnlockedKey = "railine-unlocked-countries-v3";
        const string LanguageKey = "railine-menu-language-v1";
        const string ThemeKey = "railine-dark";

        static string PathFor(string file) { return Path.Combine(Application.persistentDataPath, file); }

        public static RailineProfile LoadOrMigrate()
        {
            string path = PathFor(ProfileFile);
            string backupPath = PathFor(BackupFile);
            if (!File.Exists(path) && File.Exists(backupPath))
            {
                try { File.Copy(backupPath, path, true); }
                catch (Exception ex) { Debug.LogWarning("RAILINE profil yedeği geri yüklenemedi: " + ex.Message); }
            }
            if (File.Exists(path))
            {
                try
                {
                    RailineProfile existing = JsonUtility.FromJson<RailineProfile>(File.ReadAllText(path));
                    if (existing != null && (existing.schemaVersion == 1 || existing.schemaVersion == 2))
                    {
                        bool migrated = existing.schemaVersion < 2;
                        if (migrated) MigrateV1ToV2(existing);
                        Normalize(existing);
                        if (migrated) Save(existing); // Eski dosya .bak olarak korunur.
                        return existing;
                    }
                }
                catch (Exception ex) { Debug.LogWarning("RAILINE profil dosyası okunamadı: " + ex.Message); }
            }

            // Ana dosya bozuksa, eski sağlam yedek yeni bir migrasyondan önce denenir.
            if (File.Exists(backupPath))
            {
                try
                {
                    RailineProfile backup = JsonUtility.FromJson<RailineProfile>(File.ReadAllText(backupPath));
                    if (backup != null && (backup.schemaVersion == 1 || backup.schemaVersion == 2))
                    {
                        if (backup.schemaVersion < 2) MigrateV1ToV2(backup);
                        Normalize(backup);
                        File.Copy(backupPath, path, true);
                        Save(backup);
                        return backup;
                    }
                }
                catch (Exception ex) { Debug.LogWarning("RAILINE profil yedeği okunamadı: " + ex.Message); }
            }

            RailineProfile profile = new RailineProfile();
            profile.selectedCountry = PlayerPrefs.GetString(SelectedKey, "TR");
            profile.language = PlayerPrefs.GetString(LanguageKey, "en");
            profile.darkMode = PlayerPrefs.GetInt(ThemeKey, 1);
            profile.unlockedCountries = PlayerPrefs.GetString(UnlockedKey, "")
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(NormalizeId).Where(x => x.Length > 0).Distinct().ToArray();

            string root = Application.persistentDataPath;
            foreach (string file in Directory.GetFiles(root, "railine_save_*.json"))
            {
                try
                {
                    SaveData data = JsonUtility.FromJson<SaveData>(File.ReadAllText(file));
                    if (data == null) continue;
                    string id = NormalizeId(data.countryId);
                    if (id.Length == 0)
                    {
                        string name = System.IO.Path.GetFileNameWithoutExtension(file);
                        id = NormalizeId(name.Substring("railine_save_".Length));
                    }
                    if (id.Length > 0) PutCountry(profile, id, data);
                }
                catch (Exception ex) { Debug.LogWarning("RAILINE eski ülke kaydı atlandı (" + file + "): " + ex.Message); }
            }

            string legacyPath = PathFor("railine_save.json");
            if (File.Exists(legacyPath))
            {
                try
                {
                    SaveData legacy = JsonUtility.FromJson<SaveData>(File.ReadAllText(legacyPath));
                    if (legacy != null)
                    {
                        string id = NormalizeId(legacy.countryId);
                        PutCountry(profile, id.Length == 0 ? "TR" : id, legacy);
                    }
                }
                catch (Exception ex) { Debug.LogWarning("RAILINE eski kayıt aktarılamadı: " + ex.Message); }
            }

            double fallback = 0;
            RailineCountrySave selected = FindCountry(profile, profile.selectedCountry);
            if (selected == null && profile.countries.Count > 0) selected = profile.countries[0];
            if (selected != null && selected.data != null) fallback = selected.data.m;
            string balancePath = PathFor(BalanceFile);
            if (File.Exists(balancePath))
            {
                double parsed;
                if (double.TryParse(File.ReadAllText(balancePath), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                    fallback = Math.Max(0, parsed);
            }
            profile.companyBalance = fallback;
            if (profile.unlockedCountries.Length == 0)
                profile.unlockedCountries = new[] { NormalizeId(profile.selectedCountry) };
            if (string.IsNullOrEmpty(profile.selectedCountry)) profile.selectedCountry = "TR";
            Normalize(profile);

            // Eski dosyalar silinmez. Önce doğrulanmış yeni profil yazılır; başarısızlıkta eski kayıtlar kalır.
            Save(profile);
            return profile;
        }

        // Yeni kariyer başlangıcında tüm ülke ilerlemesini temizler;
        // kullanıcı tercihlerini (dil, tema, para birimi) korur.
        public static void ResetCareer(RailineProfile profile, string countryId)
        {
            if (profile == null) throw new ArgumentNullException("profile");
            string id = NormalizeId(countryId);
            if (id.Length == 0) id = "TR";
            profile.selectedCountry = id;
            profile.companyBalance = 0;
            profile.unlockedCountries = new[] { id };
            if (profile.countries == null) profile.countries = new List<RailineCountrySave>();
            else profile.countries.Clear();
        }

        public static SaveData GetCountry(RailineProfile profile, string countryId)
        {
            RailineCountrySave entry = FindCountry(profile, countryId);
            return entry != null ? entry.data : null;
        }

        public static void SetCountry(RailineProfile profile, string countryId, SaveData data)
        {
            if (profile == null || data == null) return;
            string id = NormalizeId(countryId);
            data.countryId = id;
            PutCountry(profile, id, data);
        }

        static readonly object SaveFileLock = new object();
        static long saveSequence;
        static long lastWrittenSequence;

        static string PrepareSaveJson(RailineProfile profile)
        {
            if (profile == null) throw new ArgumentNullException("profile");
            Normalize(profile);
            // Profil nesnesi Normalize ile bellekte doğrulanır. Her autosave'de
            // aynı JSON'u tekrar FromJson ile ayrıştırmak ana iş parçacığını gereksiz yorar.
            if (profile.schemaVersion != 2 || profile.countries == null)
                throw new IOException("Yeni RAILINE profili doğrulanamadı.");
            return JsonUtility.ToJson(profile);
        }

        static bool WriteProfileJson(long sequence, string path, string temp, string backup, string json)
        {
            // PathFor/Application.persistentDataPath ana iş parçacığında çağrılır;
            // arka plan görevi yalnızca önceden hazırlanmış dosya yollarını kullanır.
            lock (SaveFileLock)
            {
                // Eski bir arka plan görevi, daha yeni senkron kaydın üzerine yazamaz.
                if (sequence < lastWrittenSequence) return false;
                File.WriteAllText(temp, json);
                if (File.Exists(path))
                {
                    if (File.Exists(backup)) File.Delete(backup);
                    File.Copy(path, backup, true);
                    File.Delete(path);
                }
                try { File.Move(temp, path); }
                catch
                {
                    if (!File.Exists(path) && File.Exists(backup)) File.Copy(backup, path, true);
                    throw;
                }
                lastWrittenSequence = sequence;
                return true;
            }
        }

        public static void Save(RailineProfile profile)
        {
            string json = PrepareSaveJson(profile);
            string path = PathFor(ProfileFile), temp = PathFor(TempFile), backup = PathFor(BackupFile);
            long sequence = Interlocked.Increment(ref saveSequence);
            WriteProfileJson(sequence, path, temp, backup, json);
            MirrorPreferences(profile);
        }

        // JSON ve Unity dosya yolu ana iş parçacığında hazırlanır; yalnızca disk yazımı arka plandadır.
        public static Task<bool> SaveAsync(RailineProfile profile)
        {
            string json = PrepareSaveJson(profile);
            string path = PathFor(ProfileFile), temp = PathFor(TempFile), backup = PathFor(BackupFile);
            long sequence = Interlocked.Increment(ref saveSequence);
            // PlayerPrefs Unity ana iş parçacığında ve yalnızca ayar/ülke geçişlerinde
            // senkron Save() tarafından güncellenir; periyodik autosave disk JSON'u yazar.
            return Task.Run(() => WriteProfileJson(sequence, path, temp, backup, json));
        }

        public static void MirrorPreferences(RailineProfile profile)
        {
            PlayerPrefs.SetString(SelectedKey, profile.selectedCountry ?? "TR");
            PlayerPrefs.SetString(UnlockedKey, string.Join(",", profile.unlockedCountries ?? new string[0]));
            PlayerPrefs.SetString(LanguageKey, profile.language ?? "en");
            PlayerPrefs.SetInt(ThemeKey, profile.darkMode);
            PlayerPrefs.Save();
        }

        static void MigrateV1ToV2(RailineProfile profile)
        {
            // v1 kayıtlarında her ülkenin şehir ve ray indeksleri kendi SaveData'sına
            // aittir. Bu aşamada dizileri birleştirmiyoruz: ülke kimliklerini sabitleyip
            // tüm kayıtları koruyoruz. Dünya ağına aktarım sonraki aşamada bu kimliklerle
            // şehirleri eşleştirerek yapılacak.
            if (profile.countries == null) profile.countries = new List<RailineCountrySave>();
            if (profile.unlockedCountries == null) profile.unlockedCountries = new string[0];
            profile.schemaVersion = 2;
        }

        static void Normalize(RailineProfile profile)
        {
            profile.schemaVersion = 2;
            if (profile.countries == null) profile.countries = new List<RailineCountrySave>();
            if (profile.unlockedCountries == null) profile.unlockedCountries = new string[0];
            profile.selectedCountry = NormalizeId(profile.selectedCountry);
            if (profile.selectedCountry.Length == 0) profile.selectedCountry = "TR";
            // Ülke kayıtlarını kimliğe göre tekilleştir. Sonraki aşamada şehir indeksleri
            // birleştirilirken kaynak ülke kaydı ve bütün ilerleme verileri korunur.
            var normalizedCountries = new List<RailineCountrySave>();
            var countryPositions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in profile.countries)
            {
                if (entry == null || entry.data == null) continue;
                string id = NormalizeId(entry.countryId);
                if (id.Length == 0) id = NormalizeId(entry.data.countryId);
                if (id.Length == 0) continue;
                entry.countryId = id;
                entry.data.countryId = id;
                int existingIndex;
                if (countryPositions.TryGetValue(id, out existingIndex))
                    normalizedCountries[existingIndex] = entry;
                else
                {
                    countryPositions[id] = normalizedCountries.Count;
                    normalizedCountries.Add(entry);
                }
            }
            profile.countries = normalizedCountries;

            var unlocked = new HashSet<string>(profile.unlockedCountries.Select(NormalizeId)
                .Where(x => x.Length > 0), StringComparer.OrdinalIgnoreCase);
            // Kayıtlı ilerlemesi olan ülke, oyuncunun daha önce açtığı ülke kabul edilir.
            foreach (var entry in profile.countries) unlocked.Add(entry.countryId);
            unlocked.Add(profile.selectedCountry);
            profile.unlockedCountries = unlocked.OrderBy(x => x, StringComparer.Ordinal).ToArray();
            if (string.IsNullOrEmpty(profile.language)) profile.language = "en";
            profile.language = profile.language.Trim().ToLowerInvariant();
            if (profile.currency != "TL" && profile.currency != "EUR" && profile.currency != "USD") profile.currency = "TL";
            profile.companyBalance = Math.Max(0, profile.companyBalance);
        }

        static string NormalizeId(string id) { return (id ?? "").Trim().ToUpperInvariant(); }

        static RailineCountrySave FindCountry(RailineProfile profile, string id)
        {
            if (profile == null || profile.countries == null) return null;
            string normalized = NormalizeId(id);
            return profile.countries.FirstOrDefault(x => x != null && NormalizeId(x.countryId) == normalized);
        }

        static void PutCountry(RailineProfile profile, string id, SaveData data)
        {
            id = NormalizeId(id);
            if (id.Length == 0 || data == null) return;
            RailineCountrySave entry = FindCountry(profile, id);
            if (entry == null) { entry = new RailineCountrySave(); profile.countries.Add(entry); }
            entry.countryId = id;
            entry.data = data;
            data.countryId = id;
        }
    }
}
