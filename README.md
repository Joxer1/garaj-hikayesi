# Garaj Hikâyesi

Küçük bir ikinci el otomobil galerisi işlettiğin, birinci şahıs, tek oyunculu Unity oyunu. Pazara çık, araçları incele, pazarlık et, prova sürüşüne çık ve kârla sat. **Son Çıkış'tan tamamen ayrı bir projedir.**

## Windows'ta aç

1. ZIP'i klasöre çıkar. Unity Hub → **Add / Add project from disk** → içinde `Assets`, `Packages`, `ProjectSettings` olan **GarajHikayesi** klasörünü seç.
2. Unity **6000.0.75f1** ile aç; [resmî Unity indirme arşivi](https://unity.com/releases/editor/archive). Belirtilen sürüm yoksa aynı 6000.0 LTS serisinden daha yeni bir yama kullan.
3. İlk içe aktarım ve derleme bitince **Garaj Hikâyesi → Garaj sahnesini aç** (veya `Assets/Scenes/Garaj.unity`); **Play**. İlk açılışta katalog ve hazır animasyon durumları Unity tarafından oluşturulur. Dosyaları yenilediysen **Garaj Hikâyesi → Sahneyi hazırla** ile yeniden üret.
4. Bağımsız EXE için Unity Hub'dan ilgili editöre Windows Build Support ekle, sonra editörde **Garaj Hikâyesi → Windows sürümünü oluştur**. Hedef `Builds/Windows/GarajHikayesi.exe`. EXE ile `GarajHikayesi_Data` ve aynı klasörde çıkan DLL'leri birlikte taşı.

## Kontroller

| Tuş | İşlem |
| --- | --- |
| W A S D, fare | Dolaş / bak; araçta gaz, fren ve direksiyon |
| Shift / Space | Koş / zıpla; araçta Space el freni |
| E | Aracı, galeri masasını veya alıcıyı aç; test sürüşünü bitir |
| C | Araçta takip veya kaput kamerası |
| Esc | Paneli kapat / duraklat |

Kariyer **28.000 ₺** ile başlar. Her satış, gider veya satın alma otomatik kayda yazılır. Galeri masasında yeni güne geçebilir veya yer açmak için galeriyi büyütebilirsin. Masadan ve alıcıdan satış tekliflerine ulaşılır. Tamir ve yıkama, satış fiyatını iyileştirir. Önceki kayıt dosyası otomatik yedeklenir. Kayıt bu yeni oyuna aittir ve Son Çıkış'la paylaşılmaz.

## Kaynaklar ve kapsam

Ücretsiz ve yeniden dağıtıma izin veren hazır modeller, animasyonlar ve sesler paketin içinde. [Varlık kaynakları ve lisanslar](docs/THIRD-PARTY.md), [sürüş kaynağı](docs/MOTION-SOURCES.md), [arayüz kaynakları](docs/UI-SOURCES.md). Ticari referans oyunun dosyaları, markaları ve arayüzü kullanılmadı.

Bu ilk sürümde küçük bir galeri, açık deneme yolu ve tam bir alım-satım döngüsü var. Tam boy bir şehir, çok oyunculu mod veya hikâyeli kampanya bu sürümde yok. Sürüş serbest deneme, tamir ve yıkama ise ücretli galeri işlemleri; ayrı atölye mini oyunları değiller.

## Doğrulama

Ekonomi testi: `dotnet run --project tools/economy` (.NET 8). Çekirdek oyun kodu Unity 6 başvuru derlemeleriyle derlenebilir. Gerçek Unity Editöründe Play Mode, grafik ve Windows EXE testi henüz yapılmadı.

## GitHub Pages
Unity WebGL hedefi ve `main` dalından otomatik yayın akışı için [GitHub Pages kurulumu](docs/GITHUB-PAGES.md).
