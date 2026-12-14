# Kepez Belediyesi Depo Takip

Antalya Kepez Belediyesi için hazırlanan depo ve zimmet takip uygulaması (staj / demo çalışması). Belediyenin resmî yazılımı değildir.

| Klasör | İçerik | Nasıl açılır |
| --- | --- | --- |
| `web` | Tarayıcıda çalışan sürüm (HTML, CSS, JavaScript) | `index.html` dosyasına çift tıklayın (Chrome veya Edge) |
| `masaustu` | Windows Forms sürümü (C#, .NET 10, SQLite) | `dotnet run --project KepezDepoTakip` |

Web sürümünde veriler yalnızca o tarayıcıda saklanır; gerçek kurum verisi için uygun değildir.
Kurum logosu kullanım izni varsa dosyayı `web/logo.png` olarak koyun; başlıkta ve tutanaklarda görünür.

[CKALEDEPOTAKIP](https://github.com/ozeunal/CKALEDEPOTAKIP) projesinden uyarlanmıştır; özgün ekip `masaustu/README.md` dosyasında yazılıdır.

## Görseller

### Veritabanı şeması (staj defterindeki altı tablo)

Tablolar arasındaki bağlantılar tablo adlarına göre çizilmiştir. Bu şema, bu repodaki kodun tablo yapısından farklıdır.

![Veritabanı şeması](gorseller/veritabani-semasi.svg)

### Staj sonrası web demosu (örnek veriyle)

![Özet ekranı](gorseller/ozet-ekrani.png)

![Etiket yazdırma](gorseller/etiket-yazdirma.png)
