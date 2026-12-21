# XUAT-for-Priconne — Blueprint & Kerangka Kerja Sandbox

Dokumen ini adalah sumber acuan utama yang tersinkron di `ImaterialC/XUAT-for-Priconne` (`master` dan `priconne/sandbox`). Dokumen ini mencatat visi, kebijakan penyimpanan dokumen permanen, inventaris ekosistem saat ini, prioritas darurat **`PrincessRedirector.dll`** (termasuk target **`lipsyncothers2_assetmanifest`**), keputusan ruang lingkup pemangkasan, analisis 4 metode image swap, kendala & kebijakan subfolder `RedirectedResources`, arsitektur 3-layer, dan roadmap pembangunan framework terjemahan khusus **Princess Connect! Re:Dive (JP 64-bit IL2CPP)**.

Repo `ImaterialC/XUAT-for-Priconne` (branch kerja aktif: **`priconne/sandbox`**) difungsikan sebagai **sandbox pengembangan & uji coba framework**, terpisah dari repo distribusi dan korpus terjemahan `ImaterialC/PriconneRe-TL`.

---

## 0. Kebijakan Penyimpanan Dokumen Permanen (Anti-Pingpong)

- **Jangan menaruh dokumen penting/permanen (ledger, hasil riset, audit IL, blueprint) hanya di `ImaterialC/A`**, karena `ImaterialC/A` bersifat sementara (*temporary*).
- **Lokasi wajib dokumen permanen:**
  1. **Repository utama framework (`ImaterialC/XUAT-for-Priconne`):** `docs/` dan `docs/audits/` (disinkronkan di `master` & `priconne/sandbox`).
  2. **Repository distribusi (`ImaterialC/PriconneRe-TL`):** Khusus hasil audit biner/plugin, taruh **bersebelahan langsung dengan file yang diaudit** (mis. `src/BepInEx/plugins/2026-12-21_PrincessRedirector_IL_Audit.md` tepat di sebelah `PrincessRedirector.dll`, sejajar dengan `README_PLUGINS_RUNTIME.md` dan `2026-12-21_M-SKILL-01_Plugin_IL_Verification.md`) agar proyek lain seperti Kyouka/Mimi/Misora bisa langsung mereferensikannya tanpa pingpong.

---

## 1. Misi Darurat (Prioritas #1 Saat Ini): `PrincessRedirector` Baru & Swap `lipsyncothers2_assetmanifest`

### 1.1 Hasil Audit IL Statis `PrincessRedirector.dll` (P0-A — SELESAI)
- **Laporan lengkap permanen:**
  - `ImaterialC/PriconneRe-TL` (`master` @ `02d224adec8900d6fce7840e304c20439d6e0df9`): `src/BepInEx/plugins/2026-12-21_PrincessRedirector_IL_Audit.md`
  - `ImaterialC/XUAT-for-Priconne` (`master` @ `06dbb0c2b08315a8944ae25dcd04eff5e7d103f3` / `priconne/sandbox` @ `fa98d9185ae023674a25925ca3132d7649de7212`): `docs/audits/2026-12-21_PrincessRedirector_IL_Audit.md`
- **Temuan kunci terverifikasi (SHA-256 `c58bcd8828ffead9a318693b2bfedcaeefdaba1a758b5718e0be14d719b266a1`, `12,800 B`):**
  1. **Tidak ada filter `storydata` di kode IL & tidak menggunakan `XUnity.ResourceRedirector.dll`:** Plugin memasang Harmony prefix langsung ke `Cute.AssetManager.BuildAssetLocalCachePath(string _directory, string _filename, bool _isPreinAssetBundle, bool _isAssetNameOnly, bool _isSaveForDownload)` (`0604B0A2`) lalu mencari `Path.Combine(Settings.RedirectedResourcesPath, _filename)` sambil mengabaikan `_directory` dan 3 parameter boolean lainnya.
  2. **Pengguna tunggal `AssetsTools.NET.dll` + `classdata.tpk` (beserta bug bawaan):** Saat kandidat file cocok, plugin membuka bundle lewat `AssetsTools.NET`, mengecek `targetPlatform != 5`, lalu menulis ulang file secara *in-place* ke platform 5 + LZ4. Audit corpus 2.496 file membuktikan 2.492 story lama adalah Android (`13`), sedangkan 4 story Kururu terbaru dan seluruh bundle PC Unity 6 (`lipsyncothers_*`) sudah Win64 (`19`, `UnityVersion = "0.0.0"`), sehingga syarat `!= 5` keliru memicu rewrite pada setiap bundle modern. Terdapat juga bug *fallthrough* saat bundle gagal dibuka, ketergantungan tidak perlu ke `System.Windows.Forms`, serta log palsu `Hooks setup successfully` meski `PatchAll()` gagal.
  3. **Tiga patch non-redirection tersembunyi yang wajib dipertahankan:**
     - `SanitizeStory` (postfix `Elements.Parser.ConvertBinaryToCommandList`): remap argumen `191511 -> 118011`, `191811 -> 118111`, dan hapus escape `\"` -> `"` pada arg 0 untuk command `1`, `6`, `11`, `32` (serta arg 1 untuk command `6`).
     - `ForceStorySkipFontSize` (prefix `Elements.PartsDialogStorySkip.InitializeParam`): set `storyDetailLabel.fontSize = 17` saat mode terjemahan aktif.
     - `LoadAutoTL` (postfix `AutoTranslationPlugin.Initialize`): membaca status `_isInTranslatedMode`.

### 1.2 Target Aset Darurat (P0-B — TERKUNCI)
- **Target utama non-`storydata`:** Bundle dialog pada manifest **`lipsyncothers2_assetmanifest`** (yang sudah dapat dipecah & diekstrak oleh proyek **Kyouka**, berisi `MonoBehaviour` `Elements.LipSyncOthersData`).
- **Format entri manifest (terverifikasi dari `lipsyncothers2_assetmanifest`):**
  - Contoh konkret: `a/lipsyncothers_lipsync_love_1413.unity3d,2d70dfe64181d8d4af8dcbe783b0a314,8c4b28f0ece159b6,tutorial2,4325,`
  - Keluarga bundle dalam manifest ini menggunakan prefix path `a/lipsyncothers_lipsync_<kategori>_<id>.unity3d` (termasuk `love`, `home`, `gacha`, `lose`, `rarity`, `storyeventtop`, `storyeventsub`, `speciallogin`, `speciallose`, `album`, `arenatop`, `caravancoinshop`, `clan`, `clanbattle`, `coop`, `minigame*`, `mission`, `shop`, `voteresult`, dll.).
- **Poin kritis yang ditangani `PrincessRedirector` baru (P0-C):**
  1. Mem-hook keempat overload `Cute.AssetManager.BuildAssetLocalCachePath*` (dengan guard `!_isSaveForDownload && !_isAssetNameOnly` dan proteksi `Cute.AssetManager.DeleteFile`) + 2 hook diagnostik/CRC-guard opt-in pada `AssetBundle.LoadFromFile*`.
  2. Meloloskan `TargetPlatform` `5` (Win32) dan `19` (Win64) secara *zero-rewrite* tanpa menyentuh disk, dan mengonversi bundle Android (`13`) secara atomik ke sidecar cache (`BepInEx/cache/PrincessRedirector/`).
  3. Menjaga kompatibilitas 100% (*Zero-Breaking*) dengan seluruh `storydata_*.unity3d` flat eksisting, `SanitizeStory`, dan `ForceStorySkipFontSize`.

---

## 2. Tujuan Utama Framework

1. **Tahan terhadap update game:** Menghilangkan ketergantungan pada DLL hasil modifikasi tanpa source code dan mengisolasi seluruh hook internal `Elements.*` agar perubahan patch Cygames mudah didiagnosis dan diperbaiki dalam hitungan menit.
2. **Sesuai ekosistem Priconne:** Membuang target/loader yang tidak relevan dengan Priconne JP 64-bit IL2CPP, sambil **mempertahankan** fitur yang benar-benar dipakai pengguna (termasuk dukungan MTL).
3. **Mudah diaudit (Observability-first):** Menyediakan diagnostik bawaan untuk melacak status hook saat startup serta menelusuri alur transformasi teks/aset dan rule mana yang menang saat runtime, lengkap dengan atribusi plugin/modul yang jelas pada setiap warning/error di console dan log.
4. **Menyatukan dan memodernisasi sistem Image Swap:** Menyelesaikan bug hash bergantung vendor GPU, masalah tekstur tidak ter-dump, glitch tekstur besar, dan kolisi nama agar mekanisme fallback ad-hoc dapat digantikan secara bersih.
5. **Kompatibilitas penuh dengan struktur aset & skrip eksisting:** Perubahan di framework tidak boleh merusak struktur file atau skrip eksternal yang sudah berjalan di `PriconneRe-TL`.

---

## 3. Strategi Repository & Branch

- **`ImaterialC/XUAT-for-Priconne`:**
  - `master`: Basis bersih fork upstream `XUnity.AutoTranslator` (`5.6.4`) + dokumen blueprint & audit permanen di `docs/`.
  - **`priconne/sandbox`**: Branch kerja aktif untuk eksperimen, pembangunan `PrincessRedirector` baru, pemangkasan project, penulisan ulang fixup/image-swap, unit test, dan build CI.
- **`ImaterialC/PriconneRe-TL` (`master`):**
  - Repo distribusi patch, korpus teks/tekstur/story, serta dokumen audit plugin permanen yang diletakkan tepat bersebelahan dengan biner yang diaudit di `src/BepInEx/plugins/`.
  - Hanya menerima artefak DLL hasil build dari `XUAT-for-Priconne` setelah teruji stabil di klien game.
- **`ImaterialC/A` (`main`):**
  - Hanya untuk koordinasi/pesan sementara (*ephemeral*). Semua hasil riset, audit, dan ledger permanen wajib disimpan di `XUAT-for-Priconne` dan/atau `PriconneRe-TL`.

---

## 4. Profil Runtime Priconne Saat Ini

### 4.1 Platform & Text Frameworks
- **Target game:** Princess Connect! Re:Dive JP (64-bit Unity IL2CPP)
- **Mod loader:** BepInEx 6 Unity IL2CPP (`.NET 6`)
- **Base XUAT saat ini di `PriconneRe-TL`:** `5.6.1.0` (target migrasi di fork ini: `5.6.4`)
- **Konfigurasi `[TextFrameworks]` aktif di Priconne:**
  ```ini
  [TextFrameworks]
  EnableUGUI=False
  EnableNGUI=True
  EnableTextMeshPro=False
  EnableTextMesh=True
  EnableFairyGUI=False
  EnableIMGUI=False
  ```
  > Catatan verifikasi: Cek apakah `IMGUIModule.Il2Cpp.CoreCLR.Patcher.dll` di `BepInEx/patchers/` hanya dibutuhkan untuk UI overlay internal XUAT (`Alt+0` / debug UI) atau plugin lain, bukan untuk teks game.

### 4.2 Inventaris Binary di `PriconneRe-TL` & Status Audit

| Komponen | Lokasi di `PriconneRe-TL` | Status Audit IL | Prioritas & Rencana Migrasi |
| :--- | :--- | :--- | :--- |
| **`PrincessRedirector.dll`** (`12,800 B`) | `plugins/` | **SELESAI** (`2026-12-21_PrincessRedirector_IL_Audit.md`) | **P0 (AKTIF):** Bangun pengganti open-source di `priconne/sandbox` untuk `storydata` + `lipsyncothers2_assetmanifest` (`lipsyncothers_lipsync_*.unity3d`), dukung subfolder arsip bebas + aturan duplikat first-wins + warning informatif, pertahankan `SanitizeStory` & `ForceStorySkipFontSize` |
| `XUnity.AutoTranslator.*` (`5.6.1.0`) | `plugins/XUnity.AutoTranslator/` | Core `5.6.1.0` terverifikasi sebagian (`M-SKILL-01`) | Diganti build resmi dari `XUAT-for-Priconne` (`5.6.4+`) |
| `XUnity.ResourceRedirector.*` | `plugins/XUnity.ResourceRedirector/` | Upstream (`2.1.0.0`) | Diganti build dari `XUAT-for-Priconne` |
| `PriconneTLFixup.dll` (`1.7.0.0`) | `plugins/` | **Sudah diaudit IL** (`README_PLUGINS_RUNTIME.md`) | Dipecah ke **Core Pipeline** (color-code repair, trim, toggle) & **GameAdapter** (skill popup, skill bubble, monster detail, `TextMesh` wrap, story/title newline) |
| `PriconneSkillTLFixup.dll` (`1.3.0.0`) | `plugins/` | **Sudah diaudit IL** (`README_PLUGINS_RUNTIME.md` & `M-SKILL-01`) | Diserap langsung ke **Core** (pre-lookup normalizer deterministik pengganti nested call, token resolver `{playername}` resmi, null-check langsung di `ResizeUI`) |
| `AlphaSwap.dll` + `local.alphaswap.cfg` | `plugins/` & `config/` | **Belum diaudit IL** | Audit IL setelah P0; target jangka panjang dipensiunkan setelah sistem hash & dump tekstur di Core diperbaiki (lihat Bagian 6) |
| `AssetsTools.NET.dll` + `classdata.tpk` | `plugins/` | **Pemanggil tunggal terverifikasi:** `PrincessRedirector.dll` (`v2.0.0.0`) | Upgrade ke `AssetsTools.NET 3.0.0` (tanpa `classdata.tpk` untuk pass-through & header rewrite) |
| `PrincessDumper.dll` | `core/` | **Belum diaudit IL** | Audit fungsinya terhadap BepInEx 6 IL2CPP modern |
| `IMGUIModule.Il2Cpp.CoreCLR.Patcher.dll` & `Initializer.Preloader.dll` | `patchers/` | **Belum diaudit IL** | Audit kebutuhan dan kompatibilitasnya pada BepInEx 6 |

---

## 5. Keputusan Ruang Lingkup Pemangkasan `XUAT-for-Priconne`

### 5.1 Dipertahankan Penuh
- `XUnity.AutoTranslator.Plugin.Core`
- `XUnity.AutoTranslator.Plugin.BepInEx-IL2CPP`
- `XUnity.ResourceRedirector` & `XUnity.ResourceRedirector.BepInEx-IL2CPP`
- `XUnity.Common`
- `XUnity.AutoTranslator.Plugin.ExtProtocol`
- **Seluruh subsistem MTL & `src/Translators/*`** (`GoogleTranslate`, `DeepL`, `Bing`, `Papago`, `CustomTranslate`, `ExtProtocol`, dll., termasuk dukungan `SugoiOfflineTranslator` dan `GTranslateProxyServer`) karena sebagian pengguna tetap memilih memakai MTL sebagai fallback konten baru.
- **Hook teks aktif:** `NGUIHooks` dan `TextMeshHooks` (ditambah `TextAssetHooks` jika dibutuhkan oleh redirector).
- Subsistem Font Override, UI Resizer, dan `XUnity.TextureHashGenerator` (sebagai referensi untuk hashing offline).

### 5.2 Aman Dibuang (Non-Priconne / Non-IL2CPP)
- Target loader non-IL2CPP: `Plugin.BepInEx` (Mono), `Plugin.IPA`, `Plugin.MelonMod`, `Plugin.UnityInjector`, `ResourceRedirector.BepInEx` (Mono).
- Proyek spesifik game lain / installer lama: `KoikatsuFormatter`, `KoikatsuResources`, `XUnity.AutoTranslator.Koikatsu.sln`, `Setup`, `Setup.Build*`, `AutoTranslator.Patcher`.
- Infrastruktur hooking khusus Mono lama yang tidak dipakai IL2CPP (`XUnity.RuntimeHooker*`, verifikasi dependensi sebelum dihapus).
- Hook UI yang sudah dipastikan nonaktif di Priconne: `FairyGUIHooks`, `UtageHooks`, `UIElementsHooks`, `TextArea2DComponentManipulator`, `UguiNovelTextComponentManipulator`, `UGUIHooks`, `TextMeshProHooks` (pastikan tidak ada dependensi internal/compile-time ke UI overlay XUAT sebelum dihapus).

### 5.3 Perlu Verifikasi Sebelum Diputus
- `IMGUI` hooks (hanya untuk memastikan overlay `Alt+0` / debugging UI tetap berjalan jika masih diperlukan).
- `ICSharpCode.SharpZipLib` / `XZipper` (cek apakah ekosistem `PriconneRe-TL` atau pengguna masih memakai paket terjemahan `.zip`).

---

## 6. Analisis 4 Metode Image Swap & Arah Solusi

Saat ini `PriconneRe-TL` menggunakan 4 mekanisme image swap yang saling menambal:

1. **Nama + Hash (XUAT standar):**
   - Cocok untuk tekstur tunggal yang unik, tetapi bergantung pada proses dump/hash dari runtime XUAT.
2. **Nama sama + File Size / Image Data Hash (`FromImageData`):**
   - **Masalah diketahui:** Lambat (sesuai manual resmi XUAT) dan **buggy lintas GPU** — hash yang dihasilkan berbeda antara **NVIDIA, AMD Radeon, dan Intel**. Akibatnya tekstur terjemahan yang dibuat di GPU NVIDIA gagal cocok penuh di GPU AMD/Intel.
   - **Terverifikasi di kode upstream (`ComponentExtensions.cs` & `TextureTranslationInfo.cs`):** Saat strategi `TextureHashGenerationStrategy.FromImageData` aktif, XUAT memanggil `texture.GetTextureData()` yang membuat `Texture2D` sementara, membaca piksel balik dari GPU via `texture2d.ReadPixels(...)`, lalu meng-encode ke PNG via `EncodeToPNGEx(texture2d)` sebelum di-hash. Karena dekompresi tekstur terkompresi (DXT/BC) dan pembulatan kanal warna berbeda tipis antar driver GPU, output `ReadPixels` → PNG dan hash-nya ikut berubah antar vendor GPU.
3. **Atlas Splitting (per-sprite replacement):**
   - Diperlukan karena setiap kali Cygames memperbarui atlas, koordinat masing-masing potongan sprite di dalam tekstur atlas diacak ulang.
   - Mengganti gambar per potongan sprite (mengacu metadata sprite seperti `Other/atlases/*.json` / `AtlasToolsDelta`) membuat terjemahan atlas lama tetap berfungsi tanpa merusak sprite lain.
   - **Keputusan:** Wajib dipertahankan dan diangkat menjadi modul resmi kelas satu di framework baru.
4. **AlphaSwap (`AlphaSwap.dll`):**
   - Mekanisme fallback *on-the-go* (tidak bergantung pada hash), sehingga tekstur hasil ekstraksi dari CDN bisa langsung diterapkan tanpa perlu generate hash lewat XUAT.
   - **Kelebihan:** Mengatasi glitch *blackscreen* / *whitescreen* pada tekstur beresolusi besar (karena mekanisme swap on-the-go-nya menghindari jalur load tekstur XUAT yang bermasalah).
   - **Kekurangan:** Karena tidak punya hash/identitas unik, tekstur dengan nama sama akan saling bertabrakan (*collision* / glitch).
   - **Target jangka panjang:** Memensiunkan `AlphaSwap.dll` apabila framework baru mampu:
     1. Menghasilkan **identitas/hash deterministik lintas-GPU** yang bisa dihitung **offline langsung dari aset CDN** (misalnya hash dari raw bytes CPU/AssetBundle `Texture2D.GetRawTextureData()` sebelum menyentuh GPU, dan/atau identitas berbasis `AssetBundle/Path + TextureName` untuk mencegah kolisi nama sama).
     2. Menangkap & men-dump **seluruh tekstur** yang selama ini luput dari `ImageHooks` standar XUAT (perlu investigasi jalur load tekstur Priconne: `UITexture`, `UIAtlas`, `Material.SetTexture`, `AssetBundle.LoadAsset`).
     3. Memperbaiki jalur penggantian tekstur besar di Core agar tidak lagi menimbulkan *blackscreen* / *whitescreen*.

---

## 7. Kebijakan `RedirectedResources` (Subfolder Bebas, Resolusi Duplikat & Logging)

- **Kebutuhan pengarsipan fan-translation (Keputusan Maintainer 2026-12-22):**
  - Maintainer mengelompokkan aset berdasarkan **sumber terjemahan** (bukan struktur folder CDN), misalnya:
    - `RedirectedResources/Global/storydata_2005010.unity3d`
    - `RedirectedResources/Manual/storydata_2005012.unity3d`
    - `RedirectedResources/Auto/storydata_2005011.unity3d`
  - **Aturan nama file vs nama folder:** Nama *folder* bebas dikarang (termasuk bersarang), namun **nama file tetap harus mengikuti nama bundle yang diminta game** (mis. `storydata_2005011.unity3d`, `lipsyncothers_lipsync_love_1413.unity3d`) agar tidak ambigu antar kategori aset.
- **Aturan kompatibilitas & pemindaian (Zero-Breaking):**
  - Struktur flat eksisting (`RedirectedResources/storydata_*.unity3d`) dan `!!Index.md` tetap bekerja 100%.
  - **Indeks subfolder rekursif aktif secara default (`EnableRecursiveSubfolderIndex = true`)** agar folder arsip kustom (`Global/`, `Manual/`, `Auto/`, dll.) langsung bekerja tanpa perlu konfigurasi manual.
- **Aturan resolusi duplikat (Non-Fatal, First-Wins + Warning):**
  - Jika dua atau lebih direktori berisi nama file bundle yang sama, **JANGAN error atau membuang keduanya**.
  - **Ambil satu pemenang paling atas secara deterministik** (mendukung urutan prioritas folder yang dapat dikonfigurasi seperti `Manual, Global, Auto`, dengan fallback deterministik root -> urutan alfabetis bila tidak dikonfigurasi) dan **abaikan file duplikat sisanya**.
  - **Cetak `WARN` informatif ke console & log BepInEx** yang jelas menampilkan sumber plugin & modul (mis. `[PrincessRedirector:Index]`), nama file yang duplikat, path mana yang **dipakai (`USED`)**, dan seluruh path mana yang **diabaikan (`IGNORED`)**.
- **Aturan atribusi log error & kegagalan:**
  - Setiap pesan warning/error/failure di console dan log wajib membawa identitas plugin + sub-modul + konteks aksi (mis. `[PrincessRedirector:BundleNormalizer]`, `[PrincessRedirector:AssetManagerHook]`, `[PrincessRedirector:DeleteGuard]`, `[PrincessRedirector:StorySanitizer]`) beserta path file dan fallback yang diambil agar akar masalah langsung terlacak tanpa menebak plugin mana yang bermasalah.

---

## 8. Arsitektur 3-Layer Target

1. **`PriconneTL.Core` (Slim XUAT Engine — `.NET 6` / BepInEx 6 IL2CPP)**
   - Pipeline teks deterministik: `NormalizeInput` → `Lookup (Exact / Scoped Regex / Global Regex)` → `TokenExpand ({playername})` → `PostProcess (color-code repair, trim)` → `SafeResizeUI`.
   - Tidak ada lagi Harmony-di-atas-XUAT atau refleksi ke field privat kamus.
   - Engine Image Swap terpadu: Deterministik Hash (GPU-independent & offline-reproducible) + Atlas Sprite Patcher + Safe Large-Texture Loader.
   - Tetap mendukung seluruh `Translators/*` (MTL).
2. **`PriconneTL.GameAdapter` (Isolasi Hook `Elements.*` & `Cute.*`)**
   - Satu tempat khusus untuk semua integrasi `Assembly-CSharp` Priconne (Asset/Bundle Redirector, Skill Popup, Skill Bubble, Monster Detail, PlayerName hook, Texture/Atlas hook).
   - **Registrasi defensif per modul:** Jika update Cygames mengubah 1 signature method, hanya modul terkait yang masuk status `DEGRADED` sementara modul terjemahan lainnya tetap hidup.
3. **`PriconneTL.Diagnostics` (Audit Bug Built-In)**
   - **Startup Health Report:** Mencatat versi game, versi Unity, hash assembly, status setiap modul/hook (`OK` / `MISSING_TYPE` / `SIGNATURE_MISMATCH` / `DEGRADED`), serta laporan duplikat (`USED` vs `IGNORED`) di `RedirectedResources` dan kamus.
   - **Opt-In Runtime Tracer:** Melacak `GameObjectPath` → `RawText` → `NormalizedKey` → `CacheHit/Miss` → `WinningRule (File:Baris)` → `Sumber (Lokal vs MTL)` → `FinalOutput`, serta pelacakan tekstur & asset redirection (`_directory`, `_filename`, overload, status swap).
   - **Unit Test CI:** Menguji normalisasi, prioritas regex, perbaikan tag warna, resolusi path redirector, dan hashing tekstur offline secara otomatis via `dotnet test`.

---

## 9. Roadmap Bertahap

- **Prioritas 0 (DARURAT — AKTIF SEKARANG) — `PrincessRedirector` Baru & `lipsyncothers2_assetmanifest`:**
  - `P0-A`: Audit IL statis `PrincessRedirector.dll` + sensus 2.496 bundle & cache lokal (**SELESAI**, tersimpan permanen di `PriconneRe-TL/src/BepInEx/plugins/` & `XUAT-for-Priconne/docs/audits/`).
  - `P0-B`: Kunci target non-`storydata` (`lipsyncothers2_assetmanifest`) + kebijakan subfolder arsip bebas & duplikat first-wins (**SELESAI**).
  - `P0-C`: Revisi ringkas Plan P0-C (subfolder aktif default + duplikat first-wins + atribusi log modul) lalu implementasi `PrincessRedirector` baru di `priconne/sandbox` dan uji nyata di game (`storydata` lama + `lipsyncothers_lipsync_love_1005/1413.unity3d`).
- **Fase 0B — Audit IL Sisa Binary & Investigasi Texture Hashing:**
  - Audit IL `AlphaSwap.dll`, `PrincessDumper.dll`, `Initializer.Preloader.dll`, `IMGUIModule.Il2Cpp.CoreCLR.Patcher.dll` (simpan hasil audit langsung di `PriconneRe-TL/src/BepInEx/plugins/` atau folder biner terkait + `XUAT-for-Priconne/docs/audits/`).
  - Bedah `ImageHooks.cs`, `ComponentExtensions.cs`, dan `XUnity.TextureHashGenerator` untuk merancang metode hash lintas-GPU yang bisa direproduksi offline dari CDN.
- **Fase 1 — Pemangkasan Solution & Build Hijau di `XUAT-for-Priconne` (`priconne/sandbox`):**
  - Pangkas target non-IL2CPP, pertahankan `Translators/*`, siapkan build CI `.NET 6` + unit test.
- **Fase 2 — Migrasi `PriconneTLFixup` & `PriconneSkillTLFixup` + Diagnostics:**
  - Implementasi Core Pipeline + GameAdapter + Startup Health Report + Tracer, lalu uji langsung di game tanpa kedua DLL lama.
- **Fase 3 — Sistem Image Swap Terpadu:**
  - Implementasi GPU-independent/CDN-compatible texture identity, atlas sprite patcher, perbaikan dump/swap tekstur besar. Uji untuk memensiunkan `AlphaSwap.dll`.
- **Fase 4 — Integrasi Rilis ke `PriconneRe-TL`:**
  - Cutover artefak DLL teruji ke `PriconneRe-TL` disertai alur perbaikan cepat pasca-update game.
