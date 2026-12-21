# XUAT-for-Priconne — Blueprint & Catatan Sandbox

Dokumen ini mencatat visi, inventaris ekosistem saat ini, keputusan ruang lingkup, analisis masalah teknis (termasuk 4 metode image swap), dan roadmap pembangunan framework terjemahan khusus **Princess Connect! Re:Dive (JP 64-bit IL2CPP)**.

Repo `ImaterialC/XUAT-for-Priconne` difungsikan sebagai **sandbox pengembangan & uji coba framework**, terpisah dari repo distribusi dan korpus terjemahan [`ImaterialC/PriconneRe-TL`](https://github.com/ImaterialC/PriconneRe-TL).

---

## 1. Tujuan Utama

1. **Tahan terhadap update game:** Menghilangkan ketergantungan pada DLL hasil modifikasi tanpa source code dan mengisolasi seluruh hook internal `Elements.*` agar perubahan patch Cygames mudah didiagnosis dan diperbaiki dalam hitungan menit.
2. **Sesuai ekosistem Priconne:** Membuang target/loader yang tidak relevan dengan Priconne JP 64-bit IL2CPP, sambil **mempertahankan** fitur yang benar-benar dipakai pengguna (termasuk dukungan MTL).
3. **Mudah diaudit (Observability-first):** Menyediakan diagnostik bawaan untuk melacak status hook saat startup serta menelusuri alur transformasi teks/aset dan rule mana yang menang saat runtime (mengurangi kebutuhan bongkar CIL manual).
4. **Menyatukan dan memodernisasi sistem Image Swap:** Menyelesaikan bug hash bergantung vendor GPU, masalah tekstur tidak ter-dump, glitch tekstur besar, dan kolisi nama agar mekanisme fallback ad-hoc dapat digantikan secara bersih.

---

## 2. Strategi Repository

- **`ImaterialC/XUAT-for-Priconne` (Sandbox & Source Framework):**
  - Tempat seluruh eksperimen, pemangkasan project, penulisan ulang plugin fixup/redirector/image-swap, unit test, dan build CI.
  - Berbasis fork resmi `XUnity.AutoTranslator` (`5.6.4`).
  - Saat mulai mengubah kode C# inti, gunakan branch kerja (mis. `priconne/sandbox` atau `priconne/v1`) agar `master` tetap bersih bila sewaktu-waktu perlu menarik perbaikan dari upstream.
- **`ImaterialC/PriconneRe-TL` (Distribusi & Korpus):**
  - Tetap bersih sebagai repo distribusi patch, korpus teks/tekstur/story, dan pipeline CI glossary/Mimi.
  - Hanya menerima artefak DLL hasil build dari `XUAT-for-Priconne` setelah teruji stabil di klien game.

---

## 3. Profil Runtime Priconne Saat Ini

### 3.1 Platform & Text Frameworks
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

### 3.2 Inventaris Binary di `PriconneRe-TL` & Status Audit

| Komponen | Lokasi di `PriconneRe-TL` | Status Audit IL | Rencana Migrasi |
| :--- | :--- | :--- | :--- |
| `XUnity.AutoTranslator.*` (`5.6.1.0`) | `plugins/XUnity.AutoTranslator/` | Core `5.6.1.0` terverifikasi sebagian (`M-SKILL-01`) | Diganti build resmi dari `XUAT-for-Priconne` (`5.6.4+`) |
| `XUnity.ResourceRedirector.*` | `plugins/XUnity.ResourceRedirector/` | Upstream | Diganti build dari `XUAT-for-Priconne` |
| `PriconneTLFixup.dll` (`1.7.0.0`) | `plugins/` | **Sudah diaudit IL** (`README_PLUGINS_RUNTIME.md`) | Dipecah ke **Core Pipeline** (color-code repair, trim, toggle) & **GameAdapter** (skill popup, skill bubble, monster detail, `TextMesh` wrap, story/title newline) |
| `PriconneSkillTLFixup.dll` (`1.3.0.0`) | `plugins/` | **Sudah diaudit IL** (`README_PLUGINS_RUNTIME.md` & `M-SKILL-01`) | Diserap langsung ke **Core** (pre-lookup normalizer deterministik pengganti nested call, token resolver `{playername}` resmi, null-check langsung di `ResizeUI`) |
| `PrincessRedirector.dll` | `plugins/` | **Belum diaudit IL** | Audit IL dulu, lalu integrasikan untuk redirect `storydata_*.unity3d` & `Font/*.unity3d` |
| `AlphaSwap.dll` + `local.alphaswap.cfg` | `plugins/` & `config/` | **Belum diaudit IL** | Audit IL dulu; target jangka panjang dipensiunkan setelah sistem hash & dump tekstur di Core diperbaiki (lihat Bagian 5) |
| `AssetsTools.NET.dll` + `classdata.tpk` | `plugins/` | **Belum diaudit pemanggilnya** | Identifikasi pemanggil (atlas/bundle tooling), kelola versi dan update `classdata.tpk` secara eksplisit |
| `PrincessDumper.dll` | `core/` | **Belum diaudit IL** | Audit fungsinya terhadap BepInEx 6 IL2CPP modern |
| `IMGUIModule.Il2Cpp.CoreCLR.Patcher.dll` & `Initializer.Preloader.dll` | `patchers/` | **Belum diaudit IL** | Audit kebutuhan dan kompatibilitasnya pada BepInEx 6 |

---

## 4. Keputusan Ruang Lingkup Pemangkasan `XUAT-for-Priconne`

### 4.1 Dipertahankan Penuh
- `XUnity.AutoTranslator.Plugin.Core`
- `XUnity.AutoTranslator.Plugin.BepInEx-IL2CPP`
- `XUnity.ResourceRedirector` & `XUnity.ResourceRedirector.BepInEx-IL2CPP`
- `XUnity.Common`
- `XUnity.AutoTranslator.Plugin.ExtProtocol`
- **Seluruh subsistem MTL & `src/Translators/*`** (`GoogleTranslate`, `DeepL`, `Bing`, `Papago`, `CustomTranslate`, `ExtProtocol`, dll., termasuk dukungan `SugoiOfflineTranslator` dan `GTranslateProxyServer`) karena sebagian pengguna tetap memilih memakai MTL sebagai fallback konten baru.
- **Hook teks aktif:** `NGUIHooks` dan `TextMeshHooks` (ditambah `TextAssetHooks` jika dibutuhkan oleh redirector).
- Subsistem Font Override, UI Resizer, dan `XUnity.TextureHashGenerator` (sebagai referensi untuk hashing offline).

### 4.2 Aman Dibuang (Non-Priconne / Non-IL2CPP)
- Target loader non-IL2CPP: `Plugin.BepInEx` (Mono), `Plugin.IPA`, `Plugin.MelonMod`, `Plugin.UnityInjector`, `ResourceRedirector.BepInEx` (Mono).
- Proyek spesifik game lain / installer lama: `KoikatsuFormatter`, `KoikatsuResources`, `XUnity.AutoTranslator.Koikatsu.sln`, `Setup`, `Setup.Build*`, `AutoTranslator.Patcher`.
- Infrastruktur hooking khusus Mono lama yang tidak dipakai IL2CPP (`XUnity.RuntimeHooker*`, verifikasi dependensi sebelum dihapus).
- Hook UI yang sudah dipastikan nonaktif di Priconne: `FairyGUIHooks`, `UtageHooks`, `UIElementsHooks`, `TextArea2DComponentManipulator`, `UguiNovelTextComponentManipulator`, `UGUIHooks`, `TextMeshProHooks` (pastikan tidak ada dependensi internal/compile-time ke UI overlay XUAT sebelum dihapus).

### 4.3 Perlu Verifikasi Sebelum Diputus
- `IMGUI` hooks (hanya untuk memastikan overlay `Alt+0` / debugging UI tetap berjalan jika masih diperlukan).
- `ICSharpCode.SharpZipLib` / `XZipper` (cek apakah ekosistem `PriconneRe-TL` atau pengguna masih memakai paket terjemahan `.zip`).

---

## 5. Analisis 4 Metode Image Swap & Arah Solusi

Saat ini `PriconneRe-TL` menggunakan 4 mekanisme image swap yang saling menambal:

1. **Nama + Hash (XUAT standar):**
   - Cocok untuk tekstur tunggal yang unik, tetapi bergantung pada proses dump/hash dari runtime XUAT.
2. **Nama sama + File Size / Image Data Hash (XUAT fallback):**
   - **Masalah diketahui:** Lambat (sesuai manual resmi XUAT) dan **buggy lintas GPU** — hash yang dihasilkan berbeda antara **NVIDIA, AMD Radeon, dan Intel**. Akibatnya tekstur terjemahan yang dibuat di GPU NVIDIA bisa gagal cocok di GPU AMD/Intel.
   - **Hipotesis akar penyebab teknis (untuk diverifikasi di kode `XUAT`):** Strategi `FromImageData` standar XUAT membaca piksel balik dari GPU (`RenderTexture` + `Graphics.Blit` + `ReadPixels`). Dekompresi tekstur terkompresi (DXT/BC) dan pembulatan warna di driver GPU berbeda tipis antar vendor, sehingga byte hasil readback dan hash-nya ikut berubah.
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

## 6. Arsitektur 3-Layer Target

1. **`PriconneTL.Core` (Slim XUAT Engine — `.NET 6` / BepInEx 6 IL2CPP)**
   - Pipeline teks deterministik: `NormalizeInput` → `Lookup (Exact / Scoped Regex / Global Regex)` → `TokenExpand ({playername})` → `PostProcess (color-code repair, trim)` → `SafeResizeUI`.
   - Tidak ada lagi Harmony-di-atas-XUAT atau refleksi ke field privat kamus.
   - Engine Image Swap terpadu: Deterministik Hash (GPU-independent & offline-reproducible) + Atlas Sprite Patcher + Safe Large-Texture Loader.
   - Tetap mendukung seluruh `Translators/*` (MTL).
2. **`PriconneTL.GameAdapter` (Isolasi Hook `Elements.*`)**
   - Satu tempat khusus untuk semua integrasi `Assembly-CSharp` Priconne (Skill Popup, Skill Bubble, Monster Detail, PlayerName hook, Story/Font Redirector, Texture/Atlas hook).
   - **Registrasi defensif per modul:** Jika update Cygames mengubah 1 signature method, hanya modul terkait yang masuk status `DEGRADED` sementara modul terjemahan lainnya tetap hidup.
3. **`PriconneTL.Diagnostics` (Audit Bug Built-In)**
   - **Startup Health Report:** Mencatat versi game, versi Unity, hash assembly, dan status setiap modul/hook (`OK` / `MISSING_TYPE` / `SIGNATURE_MISMATCH` / `DEGRADED`).
   - **Opt-In Runtime Tracer:** Melacak `GameObjectPath` → `RawText` → `NormalizedKey` → `CacheHit/Miss` → `WinningRule (File:Baris)` → `Sumber (Lokal vs MTL)` → `FinalOutput`, serta pelacakan tekstur (nama, ukuran, format, hash, status swap/alasan skip).
   - **Unit Test CI:** Menguji normalisasi, prioritas regex, perbaikan tag warna, dan hashing tekstur offline secara otomatis via `dotnet test`.

---

## 7. Roadmap Bertahap

- **Fase 0 — Audit IL Sisa Binary & Investigasi Texture Hashing:**
  - Audit IL `PrincessRedirector.dll`, `AlphaSwap.dll`, `PrincessDumper.dll`, `Initializer.Preloader.dll`, dan pemanggil `AssetsTools.NET.dll`.
  - Cek kode hashing tekstur di `XUnity.AutoTranslator.Plugin.Core` & `XUnity.TextureHashGenerator` untuk merancang metode hash lintas-GPU yang bisa direproduksi dari CDN.
- **Fase 1 — Pemangkasan Solution & Build Hijau di `XUAT-for-Priconne`:**
  - Buat branch kerja di `XUAT-for-Priconne`, pangkas target non-IL2CPP, pertahankan `Translators/*`, siapkan build CI `.NET 6` + unit test.
- **Fase 2 — Migrasi `PriconneTLFixup` & `PriconneSkillTLFixup` + Diagnostics:**
  - Implementasi Core Pipeline + GameAdapter + Startup Health Report + Tracer, lalu uji langsung di game tanpa kedua DLL lama.
- **Fase 3 — Sistem Image Swap Terpadu & Redirector:**
  - Implementasi GPU-independent/CDN-compatible texture identity, atlas sprite patcher, perbaikan dump/swap tekstur besar, dan modul redirect story/font. Uji untuk memensiunkan `PrincessRedirector.dll` dan `AlphaSwap.dll`.
- **Fase 4 — Integrasi Rilis ke `PriconneRe-TL`:**
  - Cutover artefak DLL teruji ke `PriconneRe-TL` disertai alur perbaikan cepat pasca-update game.
