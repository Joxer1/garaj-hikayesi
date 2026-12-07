# Hazır görsel, hareket ve ses kaynakları

Bu listede yer alan varlıklar [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) lisanslıdır ve Unity kaynak projesinde yeniden dağıtılabilir. Yapımcıların katkısını görünür tutmak için kaynaklarını kaydediyoruz. Referans alınan ticari oyundan model, ses, animasyon, arayüz, marka veya kod kopyalanmadı.

| Projedeki dosya / klasör | Hazır kaynak | Yazar, uyarlama |
| --- | --- | --- |
| `Quaternius/Sedan.fbx` | [Car](https://poly.pizza/m/Cz6yDaUcM9) | Quaternius; GLB → FBX, tekerlek dönüş merkezleri ayarlandı. |
| `Quaternius/SUV.fbx` | [SUV](https://poly.pizza/m/xsMtZhBkxL) | Quaternius; GLB → FBX, tekerlek dönüş merkezleri ayarlandı. |
| `Quaternius/Sport.fbx`, `SportAtlas.png` | [Sports Car](https://poly.pizza/m/Gzj704DXdr) | Quaternius; GLB → FBX, orijinal renk atlası korundu, aks merkezlendi. |
| `Quaternius/Dealer.fbx` | [Man](https://poly.pizza/m/HMnuH5geEG) | Quaternius; GLB → FBX, model oyun ölçeğine ayarlandı. Kaynaktaki Idle, Walk, Run, Sitting, Standing, Clapping klipleri korundu. |
| `Quaternius/Customer.fbx` | [Woman Casual](https://poly.pizza/m/jpKRgGDxhk) | Quaternius; aynı ölçek ve altı hazır klip. |
| `Kenney/Suburban/` | [City Kit (Suburban)](https://kenney.nl/assets/city-kit-suburban) | Kenney, 2.0; ev, ağaç, çit ve saksı; FBX ve renk paleti. |
| `Kenney/Industrial/` | [City Kit (Industrial)](https://kenney.nl/assets/city-kit-industrial) | Kenney, 2.0; sanayi binaları ve konteyner; FBX ve renk paleti. |
| `Kenney/Car/` | [Car Kit](https://kenney.nl/assets/car-kit) | Kenney, 3.1; hatchback-araç, trafik konisi, lastik ve kutu; FBX ve renk paleti. [Yapımcının itch.io sayfası](https://kenney-assets.itch.io/car-kit), [3.1 arşivi (yapımcı yüklemesi)](https://opengameart.org/content/car-kit). |
| `PolyHaven/Asphalt*.jpg` | [Asphalt 03](https://polyhaven.com/a/asphalt_03) | Charlotte Baglioni / Dario Barresi; 1K renk, normal ve pürüzlülük dokuları. |
| `PolyHaven/Concrete.jpg` | [Concrete Floor 01](https://polyhaven.com/a/concrete_floor_01) | Poly Haven; 1K beton renk dokusu. |
| `PolyHaven/Sky.hdr` | [Kloppenheim 03 (Pure Sky)](https://polyhaven.com/a/kloppenheim_03_puresky) | Greg Zaal / Jarod Guest; 1K HDRI. |
| `Sound/Engine.wav`, `EngineLow.wav` | [Racing car engine sound loops](https://lpc.opengameart.org/content/racing-car-engine-sound-loops) | domasx2; kaynak arşivde `loop_0.wav` ve `loop_1_0.wav`. |
| `Sound/EngineStart.wav` | [Car engine start 01](https://opengameart.org/content/car-engine-start-01) | looneybits; kaynak `generic_car_startengine.wav`. |

FBX'ler hazır animasyonları taşır; Unity'de klip isimleri `HumanArmature|Idle` biçiminde görünebilir. Renk paletleri gömülü gelmezse aynı klasördeki `*Palette.png` görselini ilgili malzemenin Base Map/Albedo alanına takın. `AsphaltNormal.jpg` için Normal Map dokusu türü seçilir.

### Galeri satış ofisi (CC0)

- GuestChair: [Office Chair, Quaternius](https://poly.pizza/m/UfKvrZBK6C). Kaynak GLB, Unity için FBX'e dönüştürüldü ve oyunda tekrar renklendirildi.
- OfficePlant ve atlası: [Plant, Quaternius](https://poly.pizza/m/VwXvoIpCHP). Kaynak GLB, Unity için FBX ve PNG'ye dönüştürüldü.

### Galeri yüzeyleri ve gün batımı (CC0)

- Zeminde [Smooth Concrete Floor](https://polyhaven.com/a/smooth_concrete_floor): renk, normal, pürüzlülük ve ortam karartması.
- Duvarlarda [Painted Plaster Wall](https://polyhaven.com/a/painted_plaster_wall) ve [Worn Plaster Wall](https://polyhaven.com/a/worn_plaster_wall): zeytin yeşiline uyarlanan boya ve alt kenardaki aşınma.
- Banko ve tavanda [Oak Wood Planks](https://polyhaven.com/a/oak_wood_planks), oturaklarda [Brown Leather](https://polyhaven.com/a/brown_leather), koyu metal profillerde [Rusty Iron](https://polyhaven.com/a/rusty_iron).
- Gökyüzünde [Grasslands Sunset](https://polyhaven.com/a/grasslands_sunset): 1K panorama, WebGL için renk ayarlı ve sıkıştırılmış.
- Dokular `Assets/Resources/Showroom/Look` altında. Renk dokuları sRGB, normal ve yüzey haritaları doğrusal; WebGL için 512–1024 piksel kullanıldı. Birleşik yüzey haritalarında kırmızı metaliklik, yeşil ortam karartması, alfa parlaklık haritasıdır.
