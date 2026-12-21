# XUAT-for-Priconne — Blueprint & Catatan Sandbox

Dokumen ini mencatat visi, inventaris ekosistem saat ini, keputusan ruang lingkup, analisis masalah teknis (termasuk 4 metode image swap dan `RedirectedResources`), dan roadmap pembangunan framework terjemahan khusus **Princess Connect! Re:Dive (JP 64-bit IL2CPP)**.

Repo `ImaterialC/XUAT-for-Priconne` (branch kerja aktif: **`priconne/sandbox`**) difungsikan sebagai **sandbox pengembangan & uji coba framework**, terpisah dari repo distribusi dan korpus terjemahan [`ImaterialC/PriconneRe-TL`](https://github.com/ImaterialC/PriconneRe-TL).

---

## 1. Tujuan Utama

1. **Tahan terhadap update game:** Menghilangkan ketergantungan pada DLL hasil modifikasi tanpa source code dan mengisolasi seluruh hook internal `Elements.*` agar perubahan patch Cygames mudah didiagnosis dan diperbaiki dalam hitungan menit.
2. **Sesuai ekosistem Priconne:** Membuang target/loader yang tidak relevan dengan Priconne JP 64-bit IL2CPP, sambil **mempertahankan** fitur yang benar-benar dipakai pengguna (termasuk dukungan MTL).
3. **Mudah diaudit (Observability-first):** Menyediakan diagnostik bawaan untuk melacak status hook saat startup serta menelusuri alur transformasi teks/aset dan rule mana yang menang saat runtime (mengurangi kebutuhan bongkar CIL manual).
4. **Menyatukan dan memodernisasi sistem Image Swap:** Menyelesaikan bug hash bergantung vendor GPU, masalah tekstur tidak ter-dump, glitch tekstur besar, dan kolisi nama agar mekanisme fallback ad-hoc dapat digantikan secara bersih.
5. **Kompatibilitas penuh dengan struktur aset & skrip eksisting:** Perubahan di framework tidak boleh merusak struktur file atau skrip eksternal yang sudah berjalan di `PriconneRe-TL`.

---

## 2. Strategi Repository & Branch

- **`ImaterialC/XUAT-for-Priconne`:**
  - `master`: Dipertahankan tetap bersih dekat dengan upstream `XUnity.AutoTranslator` (`5.6.4`) agar mudah menarik perbaikan upstream bila diperlukan.
  - **`priconne/sandbox`**: Branch kerja aktif untuk eksperimen, pemangkasan project, penulisan ulang plugin fixup/redirector/image-swap, unit test, dan build CI.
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
| `PrincessRedirector.dll` | `plugins/` | **Belum diaudit IL** | Audit IL dulu, lalu integrasikan untuk redirect `storydata_*.unity3d` & `Font/*.unity3d` (dengan kompatibilitas penuh flat-folder eksisting) |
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

## 6. Catatan & Kendala `RedirectedResources` (Story / AssetBundle Swap)

- **Kondisi saat ini di `PriconneRe-TL`:**
  - Seluruh berkas bundle story terjemahan (`storydata_2009099.unity3d`, dll.) diletakkan **flat dalam satu folder** (`BepInEx/Translation/en/RedirectedResources/`), sementara file asli di struktur game/CDN adalah `2009099.unity3d` di dalam folder `storydata` (dengan nama bundle flat `storydata_2009099.unity3d`).
  - Plugin redirector saat ini **tidak bisa membaca subfolder** dan sangat sensitif terhadap penamaan persis. Akibatnya, ribuan file menumpuk di satu folder seperti raw CDN dan menyulitkan audit manual (saat ini dibantu secara manual lewat file `!!Index.md`).
- **Hasil pengecekan awal di kode XUAT (`AssetLoadedContextExtensions.cs`):**
  - Subsistem `XUnity.AutoTranslator.Plugin.Core/AssetRedirection` bawaan XUAT sebenarnya menggabungkan `Settings.RedirectedResourcesPath` dengan `parentDirectory` dan `context.GetUniqueFileSystemAssetPath(asset)`. Artinya keterbatasan flat-folder untuk `.unity3d` di Priconne kemungkinan besar berasal dari logika lookup khusus di **`PrincessRedirector.dll`** (akan dipastikan pada Fase 0 audit IL).
- **Aturan keselamatan (Zero-Breaking Policy):**
  - **Jangan merusak skrip atau struktur lama.** Dukungan struktur flat `RedirectedResources/<nama_bundle>.unity3d` dan pemakaian `!!Index.md` harus tetap bekerja 100% apa adanya.
  - **Opsi peningkatan aman saat `PrincessRedirector` ditulis ulang:** Terapkan **indeks startup rekursif opsional (backwards-compatible)**:
    1. Saat startup, scan `RedirectedResources` (dan subfolder opsional seperti `Main/`, `Character/`, `Event/` jika pengguna/maintainer ingin mengelompokkannya) lalu bangun dictionary `filename -> fullPath` di memori.
    2. Jika ada duplikat nama file yang sama di dua subfolder berbeda, laporkan keras di **Startup Health Report** (tidak diam-diam tertimpa).
    3. File yang tetap ditaruh flat di root `RedirectedResources/` tetap terbaca identik seperti sebelumnya, tanpa memaksa perubahan struktur atau skrip eksternal mana pun.
  - Jika saat audit IL ditemukan ketergantungan skrip lain terhadap path flat, fitur subfolder tetap dibuat **opt-in** sehingga tidak mematahkan alur kerja yang sudah stabil.

---

## 7. Arsitektur 3-Layer Target

1. **`PriconneTL.Core` (Slim XUAT Engine — `.NET 6` / BepInEx 6 IL2CPP)**
   - Pipeline teks deterministik: `NormalizeInput` → `Lookup (Exact / Scoped Regex / Global Regex)` → `TokenExpand ({playername})` → `PostProcess (color-code repair, trim)` → `SafeResizeUI`.
   - Tidak ada lagi Harmony-di-atas-XUAT atau refleksi ke field privat kamus.
   - Engine Image Swap terpadu: Deterministik Hash (GPU-independent & offline-reproducible) + Atlas Sprite Patcher + Safe Large-Texture Loader.
   - Tetap mendukung seluruh `Translators/*` (MTL).
2. **`PriconneTL.GameAdapter` (Isolasi Hook `Elements.*`)**
   - Satu tempat khusus untuk semua integrasi `Assembly-CSharp` Priconne (Skill Popup, Skill Bubble, Monster Detail, PlayerName hook, Story/Font Redirector, Texture/Atlas hook).
   - **Registrasi defensif per modul:** Jika update Cygames mengubah 1 signature method, hanya modul terkait yang masuk status `DEGRADED` sementara modul terjemahan lainnya tetap hidup.
3. **`PriconneTL.Diagnostics` (Audit Bug Built-In)**
   - **Startup Health Report:** Mencatat versi game, versi Unity, hash assembly, status setiap modul/hook (`OK` / `MISSING_TYPE` / `SIGNATURE_MISMATCH` / `DEGRADED`), serta deteksi konflik/duplikat di `RedirectedResources` dan kamus.
   - **Opt-In Runtime Tracer:** Melacak `GameObjectPath` → `RawText` → `NormalizedKey` → `CacheHit/Miss` → `WinningRule (File:Baris)` → `Sumber (Lokal vs MTL)` → `FinalOutput`, serta pelacakan tekstur (nama, ukuran, format, hash, status swap/alasan skip).
   - **Unit Test CI:** Menguji normalisasi, prioritas regex, perbaikan tag warna, dan hashing tekstur offline secara otomatis via `dotnet test`.

---

## 8. Roadmap Bertahap

- **Fase 0 — Audit IL Sisa Binary & Investigasi Texture Hashing:**
  - Audit IL `PrincessRedirector.dll`, `AlphaSwap.dll`, `PrincessDumper.dll`, `Initializer.Preloader.dll`, dan pemanggil `AssetsTools.NET.dll`.
  - Bedah tuntas `ImageHooks.cs`, `ComponentExtensions.cs`, dan `XUnity.TextureHashGenerator` untuk merancang metode hash lintas-GPU yang bisa direproduksi offline dari CDN.
- **Fase 1 — Pemangkasan Solution & Build Hijau di `XUAT-for-Priconne` (`priconne/sandbox`):**
  - Pangkas target non-IL2CPP, pertahankan `Translators/*`, siapkan build CI `.NET 6` + unit test.
- **Fase 2 — Migrasi `PriconneTLFixup` & `PriconneSkillTLFixup` + Diagnostics:**
  - Implementasi Core Pipeline + GameAdapter + Startup Health Report + Tracer, lalu uji langsung di game tanpa kedua DLL lama.
- **Fase 3 — Sistem Image Swap Terpadu & Redirector:**
  - Implementasi GPU-independent/CDN-compatible texture identity, atlas sprite patcher, perbaikan dump/swap tekstur besar, dan modul redirect story/font (kompatibel penuh flat + subfolder opt-in). Uji untuk memensiunkan `PrincessRedirector.dll` dan `AlphaSwap.dll`.
- **Fase 4 — Integrasi Rilis ke `PriconneRe-TL`:**
  - Cutover artefak DLL teruji ke `PriconneRe-TL` disertai alur perbaikan cepat pasca-update game.
