# PriconneBossDescFixup.dll — rancangan Rev 3

**Untuk ditinjau sebelum implementasi.** Satu DLL BepInEx 6 IL2CPP (.NET 6) menangani deskripsi monster dan boss. Pemain melihat terjemahan yang dipilih cache XUAT dan tetap bisa beralih ke teks Jepang dengan Alt+T. Penguji dapat mengamati satu boss lalu mengaktifkan plugin dengan build yang sama.

Rev 3 menggantikan desain runtime [Rev 2 beserta audit IL](https://github.com/ImaterialC/A/blob/be9fe80a08f35dc2ea862dd3c53976eee0641ed9/XUAT-for-Priconne/Plans/2026-12-23_PriconneBossDescFixup_Implementation_Plan_Rev2.md). Dasar pengembangan adalah [priconne/sandbox pada af6001e4](https://github.com/ImaterialC/XUAT-for-Priconne/tree/af6001e4eb2c2be6376ee305affbabe1455759fe). Acuan runtime adalah [PriconneRe-TL pada eb4bb995](https://github.com/ImaterialC/PriconneRe-TL/tree/eb4bb995cbf5ae314c75ee1a4f34a37c4d01f3b6/src/BepInEx).

## Keputusan yang dikunci

- **Ikuti pemenang cache XUAT untuk kedua layer.** Pakai `allowRegex=false` dan `allowToken=false`. Jangan membaca file terjemahan, menentukan prioritas file, menolak duplikat, menyimpan kamus terjemahan sendiri atau mengelola reload kedua.
- **Konflik ditangani di PriconneRe-TL.** Ke-17 kunci dengan hasil berbeda antara `0_MasterDB/Enemies.txt` dan `Enemy/BossDesc.txt` semuanya nama monster, termasuk イワノヅチ. Ada 24 kunci dengan beberapa nilai berbeda di BossDesc. Kedua angka dapat beririsan. Plugin tetap menggunakan hasil cache. Tidak ada pemindaian duplikat atau log USED/IGNORED saat startup.
- **Satu build dan satu DLL untuk disalin.** Mode Observe dan mode aktif berbagi kode. Pengamatan awal cukup memakai profil yang sudah memuat plugin lama. Tidak perlu membangun ulang hanya untuk berpindah mode.
- **Satu pemeriksaan saat startup.** Tolak pengambilalihan jika identitas atau hook tidak cocok. Pemulihan dilakukan dengan restart. Tidak ada pemulihan patch saat hot-unload.

## Verifikasi statis cache XUAT

Diperiksa dengan Mono.Cecil pada `XUnity.AutoTranslator.Plugin.Core.dll` versi 5.6.1.0, SHA-256 `f64f0d2d1708faa2426201d1c7e894f484922ea0ede61d10a88441fb06d7dcb6`. Offset berikut dalam heksadesimal.

| Bukti di DLL distribusi | Implikasi |
|---|---|
| Overload lima parameter pada TextTranslationCache.TryGetTranslation meneruskan argumen di IL_000a ke overload enam parameter dengan variabel lokal untuk source. [Sandbox juga memiliki bentuk lima parameter](https://github.com/ImaterialC/XUAT-for-Priconne/blob/af6001e4eb2c2be6376ee305affbabe1455759fe/src/XUnity.AutoTranslator.Plugin.Core/TextTranslationCache.cs#L1089). | Gunakan bentuk lima parameter. Versi distribusi dapat mengembalikan sumber pemenang bila tersedia, tetapi tidak menyediakan daftar entri yang kalah. Tracer tidak membutuhkan nama file. |
| Pada overload enam parameter, IL_002b dan IL_06e5 memeriksa allowToken. Nilai false melompat ke IL_014f dan IL_0804. IL_0d80–0d81 memeriksa allowRegex dan melompat ke IL_108d jika false, melewati Regex.Match di IL_0de8 dan IL_0f5e. | Kedua jenis pencarian dilewati. Alias spasi, template, entri yang sudah tersimpan dan fallback statis masih mungkin. HIT menyatakan hasil cache, tanpa menjamin kecocokan literal atau asal file. |
| AutoTranslationPlugin.TryTranslate di IL_0075–007c mengaktifkan regex dan dapat memanggil parser setelah MISS. | Hindari TryTranslate sebagai pengganti bridge. Kedua flag hanya mengatur lookup plugin. Jalur normal XUAT masih berlaku saat plugin tidak memberi override. |
| GetTranslationFiles mengurutkan path menurun dengan OrdinalIgnoreCase. AddTranslation memakai set_Item di IL_003e dan IL_0059. LoadTranslationFiles mengosongkan lalu mengisi ulang koleksi. | Dalam scope yang sama untuk dua file lepas tersebut, BossDesc dimuat lebih dulu dan entri valid Enemies yang dimuat kemudian menang. Entri valid terakhir dalam satu file menang. Paket lain dapat mengubah hasil akhir. Selalu baca cache aktif. |

## Alur implementasi yang diusulkan

### 1. Satu paket dengan mode observasi ringan

Gunakan `PriconneBossDescFixup.sln`, proyek plugin di `src/PriconneBossDescFixup/` dan xUnit di `test/Priconne.BossDesc.Tests/`. Kompilasi logika murni ke DLL plugin dan tautkan berkas sumber yang sama ke proyek tes. Hindari DLL Core tambahan saat distribusi. Ikuti pola referensi host non-copy-local PrincessRedirector. Resolusi tipe game dilakukan saat runtime tanpa referensi kompilasi Assembly-CSharp.

Konfigurasi `PriconneBossDescFixup.cfg` memuat Mode = Disabled, Observe, Standalone atau TakeOverVerified. Usulan awal adalah Disabled. Observe mengaktifkan pencatatan pasif. Untuk mode aktif, TraceMonsterDetails default false. Perubahan mode berlaku setelah restart.

Dalam Observe, pasang pengamat Initialize sebelum owner Harmony lama agar daftar asli masih terlihat. Amati SetText dan callback tanpa mengubah argumen, perilaku callback, layout atau patch lama. Jangan panggil lookup tambahan dalam observasi pasif karena cache dapat menyimpan hasil turunan. Ringkas satu pembukaan panel dalam sekitar sepuluh baris. Catat urutan per frame, jumlah dan batas plate, LF/CR yang di-escape, posisi 【物理】, kecocokan gabungan dengan SetText dan OriginalText, serta apakah callback untuk detailText teramati. Bedakan callback yang tidak terlihat dari MISS.

### 2. Satu pemeriksaan dan empat target

Gunakan GUID plugin baru `PriconneBossDescFixup`, owner Harmony sendiri, dependensi XUAT `gravydevsupreme.xunity.autotranslator` dan soft dependency `PriconneTLFixup`. Setelah XUAT siap dan sebelum panel pertama, cocokkan bridge, tipe, signature, akses label, dan inventaris Harmony. Semua target berikut adalah metode instance void di Elements.

| Target | Patch lama di PriconneTLFixup.Patches |
|---|---|
| PartsMonsterDetailTextController.Initialize(Il2CppSystem.Collections.Generic.List&lt;string&gt;, int, int, PartsEnemyTag+TagUnitInfo) | SkillDescriptionPatch.Prefix |
| PartsMonsterDetailTextPlate.SetText(string) | MonsterDetailOverflowPatch.Postfix |
| PartsDialogMonsterDetail.InitializeParam(ParamDialogCommonAbstract) | MonsterDetailScrollContainerPatch.Postfix |
| PartsDialogMonsterDetail.OnDestroy() | MonsterDetailScrollContainerPatch2.Postfix |

Standalone mensyaratkan plugin lama tidak ada dan target bebas konflik. TakeOverVerified mensyaratkan GUID `PriconneTLFixup`, versi 1.7.0, SHA-256 `81935febcf3682ac580504cbf95a96319a1420723c684f626115c1b3b53ff1c6`, owner `com.github.kevga.priconnetlfixup`, serta keempat pasangan target dan metode patch yang tepat dan unik. Jika ada ketidakcocokan, catat CONFLICT dan jangan ubah patch apa pun.

Setelah pemeriksaan lolos, khusus TakeOverVerified lepaskan hanya empat pasangan dengan `Harmony.Unpatch(MethodBase, MethodInfo)`. Kedua mode aktif kemudian memasang hook baru pada empat target. Aktifkan perilaku setelah seluruh pemasangan berhasil. Jangan melepas semua patch seorang owner. Jika operasi gagal di tengah jalan, catat PATCH_FAILED dan langkah terakhir. Sebagian hook lama mungkin sudah terlepas. Hentikan aktivasi, tutup game, hapus DLL baru dan mulai ulang. Jangan mengklaim pemulihan otomatis.

### 3. Lookup dan tampilan

1. Pada Initialize, simpan daftar asli per generasi controller. Lewati daftar null, kosong, seluruhnya spasi atau berisi elemen null. Pertahankan baris kosong, awalan, indentasi dan semua pemisah internal. Gabungkan dengan satu LF nyata antaritem. Untuk beberapa item, ganti hanya argumen pertama melalui ref dengan daftar IL2CPP baru berisi satu blok Jepang. ID dan tag tetap utuh.
2. Di prefix SetText, kaitkan detailText dengan controller aktif sebelum setter native berjalan. Gunakan identitas native yang masih valid dan generasi panel. Dalam callback `ITranslator.RegisterOnTranslatingCallback`, syaratkan label yang tepat, OriginalText yang sama dengan blok asli dan perilaku Default. Jangan mencocokkan label berdasarkan teks saja.
3. Bind sekali akses ke AutoTranslationPlugin.Current, TextCache internal, GetCacheKey privat dan overload lima parameter. Saat callback, ambil instance dan cache terkini. Ikuti scope komponen dari TranslationScopeHelper.GetScope(label) dan flag ComponentExtensions.IsSpammingComponent(label) untuk GetCacheKey. Ikuti pemeriksaan IsTranslatable dan template XUAT. Panggil `cache.TryGetTranslation(key, false, false, scope, out value)` secara sinkron. Gunakan hasil sebagaimana dikembalikan. Jangan menjalankan Untemplate dua kali atau memulai TranslateAsync.
4. **Layer1** mencari blok gabungan. Jika MISS, **Layer2** mencari setiap plate asli yang berisi teks dengan aturan cache yang sama. Pertahankan slot kosong. Untuk satu plate identik, hindari pencarian ulang. Catat HIT/MISS per layer saat tracer aktif. Jangan melaporkan layer yang dilewati sebagai MISS.
5. Berikan OverrideTranslatedText hanya untuk blok utuh atau hasil per plate yang lengkap. Jika hasil kosong, identik dengan input, sebagian, atau bridge gagal, biarkan XUAT menangani blok asli. Simpan hanya data panel asli selama diperlukan. Jangan menulis Inggris langsung ke label. XUAT mengelola Alt+T dan hook lama yang memblokir SetText tetap dihormati. Sesudah reload, lookup berikutnya membaca cache terbaru. Perubahan langsung pada panel terbuka perlu diuji.
6. Pada SetText postfix, gunakan ResizeHeight untuk detailText. Ikuti pengukuran Rev 2 setelah perubahan teks, tunggu satu frame untuk tinggi, pertahankan X/Z dan hitung Y dari Y lokal sibling aktif terendah selain diri sendiri dikurangi `height / 2` dengan pembagian integer. Tanpa anchor yang valid, biarkan posisi tetap. Setelah tiga frame tambahan, perbarui drag yang valid. Aktifkan scroll view pada InitializeParam. Batalkan pekerjaan ketika panel berganti, dipakai ulang atau dihancurkan. Jeda ini hanya untuk layout.

## Pemeriksaan sebelum rilis

- **Satu build Release.** Uji gabungan LF, batas kosong, HIT utuh, HIT per plate, hasil sebagian, scope, cache berubah, label digunakan ulang, dan CONFLICT tanpa perubahan. Periksa bahwa hanya satu DLL plugin perlu disalin.
- **Satu boss untuk observasi awal.** Pastikan daftar terlihat sebelum penggabungan dan callback mengenai label yang benar. Bila bukti tidak cukup, catat bagian yang belum terlihat. Jangan menebak pemisah atau memaksa override.
- **Mode aktif dengan build yang sama.** Pada salinan distribusi tanpa kedua file regex, periksa boss modern, kasus legacy, Shadow dan MISS. Pastikan Alt+T dua arah saat panel terbuka, reload lalu buka ulang, scroll sampai akhir, panel berulang dan skill popup lain tetap berfungsi. Bandingkan hasil cache dengan tampilan aktual.
- **Korpus terpisah.** Pindahkan literal yang masih diperlukan, cakup nama Shadow di luar panel dan variasi TP, lalu periksa ekspor Mimi termasuk override bulanan. Penghapusan MobsRegex.txt dan ShadowRegex.txt menunggu bukti cakupan.

Verifikasi saat ini terbatas pada berkas, source dan IL. Belum ada implementasi, build atau pengujian client. Kredit untuk Dakari atas target hook dan layout awal, serta Cornelia atas pemisahan plugin, lookup, diagnostik dan integrasi Mimi.
