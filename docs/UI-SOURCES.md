# Arayüz: kaynaklar ve tasarım

- [Unity 6 — IMGUI](https://docs.unity3d.com/6000.0/Documentation/Manual/GUIScriptingGuide.html): hazır `OnGUI`, `GUI.Button`, etiket ve giriş kontrolleri.
- [Unity 6 — GUI.BeginScrollView](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/GUI.BeginScrollView.html): pazar/teklif ve kontrol listelerinin yerleşimi, küçük pencerede taşmayı önleme.
- [Unity 6 — Cursor.lockState](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Cursor-lockState.html): birinci şahıs oynanış sırasında nişan, menü açıkken serbest imleç.
- Uygulanan beceriler: kullanıcının oyun beceri kütüphanesindeki **design-glass-game-hud** ve **build-wayfinder-hud**. Bilgi, fiyat ve eylemin hiyerarşisi; yüksek kontrastlı, bulanıklık kullanmayan paneller; küçük nişangâh ve ekrandan bağımsız oyun durumu.
- [Unity uGUI](https://github.com/Unity-Technologies/uGUI) incelendi, fakat tek bir çıkış noktası ve bağımlılıksız çalıştırma için pakete eklenmedi. Menü yerleşimi ve Türkçe metinler bu oyuna özgü; referans oyunun ekranları, logoları, fontları ve kodu kullanılmadı. Unity'nin mevcut fontu ve IMGUI kontrolleri kullanıldı; dış UI dosyası kopyalanmadı.

## Test önerileri

1. Ana menüden kayıt yokken **Devam et** kapalı; **Yeni oyun** ve **Kontroller** açık.
2. Bir kayıt varken **Devam et** kaydı yükler; **Yeni oyun** önce onay ister.
3. Fare, ↑/↓/Tab ve Enter ile menüler; ESC ile sahaya dönüş. Oyun sahasında hareket için fare kilitli, menüde serbest.
4. Pazar/pazarlık panelinde kaydırma, etkin ve devre dışı seçenekler. Yetersiz bütçede neden bilgisi etiketin altında görünür.
5. 960×540, 1280×720 ve geniş ekranda HUD’u koyu ve açık zeminlerde dene; canlı verinin gün ve bakiye ile aynı olduğunu doğrula.
