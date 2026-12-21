# XUAT-for-Priconne — Blueprint & Kerangka Kerja Sandbox

Dokumen ini adalah sumber acuan utama yang tersinkron di `ImaterialC/XUAT-for-Priconne` (`master` dan `priconne/sandbox`). Dokumen ini mencatat visi, kebijakan penyimpanan dokumen permanen, inventaris ekosistem saat ini, prioritas darurat **`PrincessRedirector.dll`** (termasuk target **`lipsyncothers2_assetmanifest`**), keputusan ruang lingkup pemangkasan, analisis 4 metode image swap, kendala `RedirectedResources`, arsitektur 3-layer, dan roadmap pembangunan framework terjemahan khusus **Princess Connect! Re:Dive (JP 64-bit IL2CPP)**.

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
  - `ImaterialC/PriconneRe-TL` (`master` @ `37d0859cdc187ec70a6c05fd9f91eb1e00d3bd93`): `src/BepInEx/plugins/2026-12-21_PrincessRedirector_IL_Audit.md`
  - `ImaterialC/XUAT-for-Priconne` (`master` @ `9a2b1c647a813f4e46c686f71f23eb3a8bcd7681` / `priconne/sandbox` @ `7ebece6766ee72d695b3f1faee40aeec10a3a6a2`): `docs/audits/2026-12-21_PrincessRedirector_IL_Audit.md`
- **Temuan kunci terverifikasi (SHA-256 `c58bcd8828ffead9a318693b2bfedcaeefdaba1a758b5718e0be14d719b266a1`, `12,800 B`):**
  1. **Tidak ada filter `storydata` di kode IL & tidak menggunakan `XUnity.ResourceRedirector.dll`:** Plugin memasang Harmony prefix langsung ke `Cute.AssetManager.BuildAssetLocalCachePath(string _directory, string _filename, bool _isPreinAssetBundle, bool _isAssetNameOnly, bool _isSaveForDownload)` (`0604B0A2`) lalu mencari `Path.Combine(Settings.RedirectedResourcesPath, _filename)` sambil mengabaikan `_directory` dan 3 parameter boolean lainnya.
  2. **Pengguna `AssetsTools.NET.dll` + `classdata.tpk` (beserta bug bawaan):** Saat kandidat file cocok, plugin membuka bundle lewat `AssetsTools.NET`, mengecek `targetPlatform != 5`, lalu menulis ulang file secara *in-place* ke platform 5 + LZ4. Terdapat bug *fallthrough* saat bundle gagal dibuka (tetap lanjut memproses objek null/parsial), ketergantungan tidak perlu ke `System.Windows.Forms`, serta log palsu `Hooks setup successfully` meski `PatchAll()` gagal.
  3. **Tiga patch non-redirection tersembunyi yang wajib dipertahankan:**
     - `SanitizeStory` (postfix `Elements.Parser.ConvertBinaryToCommandList`): remap argumen `191511 -> 118011`, `191811 -> 118111`, dan hapus escape `\"` -> `"` pada arg 0 untuk command `1`, `6`, `11`, `32` (serta arg 1 untuk command `6`).
     - `ForceStorySkipFontSize` (prefix `Elements.PartsDialogStorySkip.InitializeParam`): set `storyDetailLabel.fontSize = 17` saat mode terjemahan aktif.
     - `LoadAutoTL` (postfix `AutoTranslationPlugin.Initialize`): membaca status `_isInTranslatedMode`.

### 1.2 Target Aset Darurat (P0-B — TERKUNCI)
- **Target utama non-`storydata`:** Teks berbasis TextMesh / dialog lipsync yang tertanam pada manifest **`lipsyncothers2_assetmanifest`** (yang sudah dapat dipecah & diekstrak oleh proyek **Kyouka**).
- **Format entri manifest (terverifikasi dari `lipsyncothers2_assetmanifest`):**
  - Contoh konkret: `a/lipsyncothers_lipsync_love_1413.unity3d,2d70dfe64181d8d4af8dcbe783b0a314,8c4b28f0ece159b6,tutorial2,4325,`
  - Keluarga bundle dalam manifest ini menggunakan prefix path `a/lipsyncothers_lipsync_<kategori>_<id>.unity3d` (termasuk `love`, `home`, `gacha`, `lose`, `rarity`, `storyeventtop`, `storyeventsub`, `speciallogin`, `speciallose`, `album`, `arenatop`, `caravancoinshop`, `clan`, `clanbattle`, `coop`, `minigame*`, `mission`, `shop`, `voteresult`, dll.).
- **Poin kritis yang perlu diverifikasi/ditangani oleh `PrincessRedirector` baru (P0-C):**
  1. Menelusuri di runtime klien apakah `a/lipsyncothers_lipsync_*.unity3d` melewati `Cute.AssetManager.BuildAssetLocalCachePath` overload 5-arg (`0604B0A2`) atau overload saudara (`0604B0A1`, `0604B09B/0604B09C`, `0604B0A3`), serta apakah parameter `_filename` yang datang berupa nama logis (`lipsyncothers_lipsync_love_1413.unity3d`), path relatif (`a/lipsyncothers_lipsync_love_1413.unity3d`), atau nama hash cache (`2d70dfe64181d8d4af8dcbe783b0a314`).
  2. Memastikan bundle hasil repack Kyouka (mis. `lipsyncothers_lipsync_love_1413.unity3d`) dapat di-swap secara aman tanpa dirusak oleh `AssetsTools.NET` *in-place rewrite* yang rapuh (hindari menulis ulang bila sudah platform 5 atau jika terjadi error load, tangani kegagalan dengan fallback bersih tanpa crash).
  3. Menjaga kompatibilitas 100% (*Zero-Breaking*) dengan seluruh `storydata_*.unity3d` flat eksisting, `SanitizeStory`, dan `ForceStorySkipFontSize`.

---

## 2. Tujuan Utama Framework

1. **Tahan terhadap update game:** Menghilangkan ketergantungan pada DLL hasil modifikasi tanpa source code dan mengisolasi seluruh hook internal `Elements.*` agar perubahan patch Cygames mudah didiagnosis dan diperbaiki dalam hitungan menit.
2. **Sesuai ekosistem Priconne:** Membuang target/loader yang tidak relevan dengan Priconne JP 64-bit IL2CPP, sambil **mempertahankan** fitur yang benar-benar dipakai pengguna (termasuk dukungan MTL).
3. **Mudah diaudit (Observability-first):** Menyediakan diagnostik bawaan untuk melacak status hook saat startup serta menelusuri alur transformasi teks/aset dan rule mana yang menang saat runtime (mengurangi kebutuhan bongkar CIL manual).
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
| **`PrincessRedirector.dll`** (`12,800 B`) | `plugins/` | **SELESAI** (`2026-12-21_PrincessRedirector_IL_Audit.md`) | **P0 (AKTIF):** Bangun pengganti open-source di `priconne/sandbox` untuk `storydata` + `lipsyncothers2_assetmanifest` (`lipsyncothers_lipsync_*.unity3d`), pertahankan `SanitizeStory` & `ForceStorySkipFontSize` |
| `XUnity.AutoTranslator.*` (`5.6.1.0`) | `plugins/XUnity.AutoTranslator/` | Core `5.6.1.0` terverifikasi sebagian (`M-SKILL-01`) | Diganti build resmi dari `XUAT-for-Priconne` (`5.6.4+`) |
| `XUnity.ResourceRedirector.*` | `plugins/XUnity.ResourceRedirector/` | Upstream (`2.1.0.0`) | Diganti build dari `XUAT-for-Priconne` |
| `PriconneTLFixup.dll` (`1.7.0.0`) | `plugins/` | **Sudah diaudit IL** (`README_PLUGINS_RUNTIME.md`) | Dipecah ke **Core Pipeline** (color-code repair, trim, toggle) & **GameAdapter** (skill popup, skill bubble, monster detail, `TextMesh` wrap, story/title newline) |
| `PriconneSkillTLFixup.dll` (`1.3.0.0`) | `plugins/` | **Sudah diaudit IL** (`README_PLUGINS_RUNTIME.md` & `M-SKILL-01`) | Diserap langsung ke **Core** (pre-lookup normalizer deterministik pengganti nested call, token resolver `{playername}` resmi, null-check langsung di `ResizeUI`) |
| `AlphaSwap.dll` + `local.alphaswap.cfg` | `plugins/` & `config/` | **Belum diaudit IL** | Audit IL setelah P0; target jangka panjang dipensiunkan setelah sistem hash & dump tekstur di Core diperbaiki (lihat Bagian 6) |
| `AssetsTools.NET.dll` + `classdata.tpk` | `plugins/` | **Pemanggil terverifikasi:** `PrincessRedirector.dll` (`v2.0.0.0`) | Kelola versi secara eksplisit; audit apakah ada plugin lain yang juga memakainya |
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

## 7. Catatan & Kendala `RedirectedResources` (Story & AssetBundle Swap)

- **Kondisi saat ini di `PriconneRe-TL`:**
  - Seluruh berkas bundle story terjemahan (`storydata_2009099.unity3d`, dll.) diletakkan **flat dalam satu folder** (`BepInEx/Translation/en/RedirectedResources/`), sementara file asli di struktur game/CDN adalah `2009099.unity3d` di dalam folder `storydata` (dengan nama bundle flat `storydata_2009099.unity3d`).
  - Dari audit IL `PrincessRedirector.dll`, penyebab struktur wajib flat adalah `Path.Combine(Settings.RedirectedResourcesPath, _filename)` yang mengabaikan parameter `_directory`. Ribuan file akhirnya menumpuk di satu folder seperti raw CDN dan menyulitkan audit manual (saat ini dibantu lewat `!!Index.md`).
- **Aturan keselamatan (Zero-Breaking Policy):**
  - **Jangan merusak skrip atau struktur lama.** Dukungan struktur flat `RedirectedResources/<nama_bundle>.unity3d` dan pemakaian `!!Index.md` harus tetap bekerja 100% apa adanya.
  - **Target `PrincessRedirector` baru (P0-C):**
    1. Mendukung **`storydata` + `lipsyncothers_lipsync_*.unity3d`** (serta bundle lain secara umum lewat mekanisme resolusi path yang jelas).
    2. Mendukung indeks startup rekursif **opsional (opt-in & backwards-compatible)** untuk subfolder agar audit lebih bersih tanpa merusak skrip lama, dengan deteksi keras bila ada nama bundle duplikat.
    3. Menyediakan log diagnostik (startup health report & trace opt-in saat `Cute.AssetManager` atau bundle loader dipanggil).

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
   - **Startup Health Report:** Mencatat versi game, versi Unity, hash assembly, status setiap modul/hook (`OK` / `MISSING_TYPE` / `SIGNATURE_MISMATCH` / `DEGRADED`), serta deteksi konflik/duplikat di `RedirectedResources` dan kamus.
   - **Opt-In Runtime Tracer:** Melacak `GameObjectPath` → `RawText` → `NormalizedKey` → `CacheHit/Miss` → `WinningRule (File:Baris)` → `Sumber (Lokal vs MTL)` → `FinalOutput`, serta pelacakan tekstur & asset redirection (`_directory`, `_filename`, overload, status swap).
   - **Unit Test CI:** Menguji normalisasi, prioritas regex, perbaikan tag warna, resolusi path redirector, dan hashing tekstur offline secara otomatis via `dotnet test`.

---

## 9. Roadmap Bertahap

- **Prioritas 0 (DARURAT — AKTIF SEKARANG) — `PrincessRedirector` Baru & `lipsyncothers2_assetmanifest`:**
  - `P0-A`: Audit IL statis `PrincessRedirector.dll` (**SELESAI**, disimpan di `PriconneRe-TL/src/BepInEx/plugins/` & `XUAT-for-Priconne/docs/audits/`).
  - `P0-B`: Kunci target non-`storydata` (**SELESAI**: `lipsyncothers2_assetmanifest`, contoh `a/lipsyncothers_lipsync_love_1413.unity3d`).
  - `P0-C`: Desain (`Plan` mode, `Tier 4 / Smart Agent`) & implementasi `PrincessRedirector` baru di `priconne/sandbox`, uji nyata di game (`storydata` lama + `lipsyncothers_lipsync_love_1413.unity3d`).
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
