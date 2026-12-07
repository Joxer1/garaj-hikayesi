# Hazır hareket kodu ve uyarlama

- **UniKart**, DAIKI, MIT: [Kart.cs, sabit kaynak sürümü](https://github.com/eviltwo/UniKart/blob/619b3ec92cfe0b77c4571b0f70bf133c5af1b399/UniKart/Assets/UniKart/Scripts/Runtime/Kart.cs). Lastiğin gövde sağ eksenindeki kaymasını ayrı ölçen ve yanal kuvvetle azaltan bölüm, galeriye uygun düşük hız ve el freniyle çalışacak biçimde uyarlanmıştır. Orijinal Unity projesi, sesleri veya modelleri kullanılmamıştır.
- Unity resmi API rehberleri: [CharacterController.Move](https://docs.unity3d.com/ScriptReference/CharacterController.Move.html), [Rigidbody.AddForce](https://docs.unity3d.com/ScriptReference/Rigidbody.AddForce.html), [Physics.SphereCastNonAlloc](https://docs.unity3d.com/ScriptReference/Physics.SphereCastNonAlloc.html). Yürüme, kamera ve etkileşim bağlantısı bu proje için entegre edilmiştir.

## UniKart MIT bildirimi

```
MIT License

Copyright (c) 2025 DAIKI

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

```

Unity 6000.0.75 API başvurularına karşı C# derleme kontrolü yapıldı. Oyun içi sürüş ve kamera hissini kontrol etmek için Unity Play Mode gerekir: bir araçla düz yolda hızlanma/fren, düşük ve yüksek hızda direksiyon, geri manevra, duvar çarpışması ve iki tarafı kapalı çıkış noktası sırayla denenmelidir.
