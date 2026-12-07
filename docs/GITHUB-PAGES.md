# Garaj Hikâyesi'ni GitHub'da yayınlama

Bu proje Son Çıkış deposuna eklenmez. Ayrı bir deponun `main` dalına alınır. GitHub ayarlarında `Settings → Pages → Build and deployment → Source → GitHub Actions` seçilir. GitHub Free ile Pages yayınlamak için depo public olmalıdır. Kaynak kodunu herkese açmak istemiyorsan Pages planı ve erişim ayarlarını önce kontrol et.

GitHub Actions, Unity 6000.0.75f1 WebGL imajıyla Unity sürümünü derleyip Pages'e yükler. Tek seferlik Unity etkinleştirmesi için [GameCI Unity lisans kılavuzu](https://game.ci/docs/github/activation/) kullanılmalı. Bu akışta gerekli repo Actions secrets: `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD`. Değerleri **sadece GitHub secrets alanına** gir; dosyaya, depoya veya sohbete koyma. Unity lisansını CI sistemine koymayı istemiyorsan, Unity kurulu ve etkinleştirilmiş bir bilgisayardan WebGL derlemesi almak farklı bir seçenektir; bilgisayar dışındaki yeni otomatik derlemeler için ayrıca yapılandırma gerekir.

Her `main` güncellemesi otomatik derleme başlatır. Derleme veya paket kontrolü başarısızsa mevcut canlı sürüm yerinde kalır. Yayın işi, Pages adresinde `build.json` ile doğru commit’in sunulduğunu kontrol eder. Birinci sürüm ancak ilk otomatik derleme ve tarayıcı açılışı tamamlandığında yayında sayılır.

Yerelde Unity Hub'dan **Web Build Support** modülünü kur, editörde **Garaj Hikâyesi → Web sürümünü oluştur** seç. Çıktı `Builds/WebGL` içinde. `index.html` dosyasına çift tıklamak yerine klasörü bir HTTP sunucusuyla aç. Oyun kayıtları aynı tarayıcı profili ve site adresinde kalır. Bu Web sürümü masaüstü fare/klavye için hazırlanmıştır.
