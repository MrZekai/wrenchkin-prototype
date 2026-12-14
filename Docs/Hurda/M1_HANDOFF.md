# HURDA TEPESİ — Milestone 1 devir notu

## Ne yapıldı
- `Assets/Hurda/Hurda.unity`: tek nesne + `HurdaBootstrap`. Her şey `Start` içinde kodla kurulur (kamera, tepe, gökyüzü, 3 parallax tepe, MOTE-01, HUD).
- Fizik Physics2D: gövde `Rigidbody2D + PolygonCollider2D`, iki teker `CircleCollider2D`, `WheelJoint2D` (arka teker motorlu). 3D model sadece görsel; teker dönüşü/süspansiyon konumu `LateUpdate`'te modele kopyalanır (sağ/sol çift tek 2D tekeri paylaşır).
- Girdi sadece eski `UnityEngine.Input`: sağ yarı = GAZ, sol yarı = FREN/GERİ; editörde D/→ ve A/←. Havada GAZ = burun yukarı, FREN = burun aşağı.
- Dört parça (Teker, Motor, Batarya, Taşıyıcı) A/B; başlangıç/bitiş ekranındaki dört küçük düğmeyle değişir ve modelde `MoteModelRig.Configure` ile görünür şekilde değişir.
- Arazi: seed 1977, 800 m, ilk 15 m düz, 20 m'de ilk zıplama tümseği, mesafeyle artan genlik. Tek `EdgeCollider2D` + tek şerit mesh.
- Bitiş kuralları: kafa tetikleyicisi yere değerse çarpma; gövde 1,5 sn ters; batarya bitip hız < 0,3 m/s 2 sn. Bitişte 0,3 sn ağır çekim, sonra "TAP" ekranı. 0,4 sn sonra dokununca anında yeniden başlar (sahne yüklemesi yok).
- Eklenenler/değişenler: `Packages/manifest.json` (physics2d, ugui 2.0.0), `Assets/Wrenchkin.asmdef` (+`UnityEngine.UI` referansı, uGUI için şart), `WrenchBuild.cs` (sahne, ürün adı "Hurda Tepesi", paket kimliği aynı kaldı), `Assets/Tests/HurdaTests.cs`.

## APK
`Wrenchkin > Build Android` menüsü → `Builds/Wrenchkin.apk` (Development build). Bu ortamda Unity yok; derleme ve APK üretimi YAPILMADI.

## Test sonuçları
Henüz çalıştırılmadı (Unity bu ortamda yok). Kod elle gözden geçirildi, derleme doğrulanmadı. İlk iş: Unity'de Test Runner > PlayMode > `HurdaTests` ve mevcut `CampaignTests`/`RelayTests`. MOTE-01 FBX (`Assets/Resources/MOTE-01/MOTE-01_v1.2_Modular.fbx`) git'te yok; `Tools/Blender/v12/export_unity_fbx.py` ile üretilmeli, yoksa `BootsWithRigAndNoErrors` düşer.

## Bilinen his sorunları (tahmin, test edilmedi)
- Gazda arka teker çekişi/wheelie dengesi ölçülmedi; arka tarafa devrilme olabilir.
- Hız ~12 m/s'ye çıkınca ilk tümsekten sonra iniş çok sert veya çok yumuşak olabilir.
- Yakın taraftaki tekerler perspektiften dolayı zeminin biraz "önünde" görünebilir (model z=0 düzleminde, yer de z=0).
- Parça B değerleri farkı yeterince hissettirmeyebilir (özellikle Taşıyıcı B, sadece ağırlık merkezi).
- Düz renk tepeler/gökyüzü geçici; renkler doğrusal renk uzayında gama düzeltmesi shader'da yapılıyor.

## Önce değiştirilecek HurdaTuning değerleri
`MotorMaxTorque` (70) ve `WheelFriction` (1,4) → hızlanma/wheelie; `AirTiltTorque` (14) ve `MaxAngularVelocity` (300) → havada kontrol; `SuspensionHz` (4,0) / `SuspensionDamping` (0,7) → zıplama hissi; `ComY` (-0,15) → devrilme; `BumpHeight` (1,1) → ilk zıplama; `AmpEnd` (1,8) → zorluk artışı; `BatterySeconds` (50); `CamLookAhead` (3).

## Sanat dosyaları (hepsi isteğe bağlı, `Assets/Hurda/Resources`)
`bg_sky.png` (2048x1024), `bg_far.png`, `bg_mid.png`, `bg_near.png` (4096x1024, yatay döşenebilir, alfa), `ground_tex.png` (1024x1024, döşenebilir). Dosya varsa üretilen placeholder yerine otomatik kullanılır.
