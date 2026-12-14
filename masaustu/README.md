# Antalya Kepez Belediyesi - Depo Takip

Depodaki ve zimmetteki cihazları takip eden Windows masaüstü uygulaması (C#, Windows Forms, .NET 10, SQLite).

Bu uygulama Antalya Kepez Belediyesi'nin resmî yazılımı değildir.

## Özellikler

- Cihaz ekleme, güncelleme, silme
- Durum takibi (Depoda, Zimmetli, Arızalı, Hurda) ve zimmetli personel
- Cihaz tipi ve müdürlük listeleri
- Türkçe karakter duyarlı arama, durum ve müdürlük filtresi
- Hareket geçmişi
- Excel için CSV dışa aktarma
- Zimmet ve iade tutanağı (tarayıcıdan yazdırılır veya PDF kaydedilir)
- Arıza / bakım takibi: arıza açma, servise gönderme, onarımı kapatma
- Garanti bitiş tarihi ve 30 gün kala uyarı
- Özet ekranı ve müdürlüklere göre grafik
- Sarf malzeme stoku ve azalan stok uyarısı
- Kullanıcı girişi: Yönetici ve Personel
- Her açılışta otomatik yedek (`yedek` klasörü, son 10 kopya)

İlk açılışta yönetici hesabını siz oluşturursunuz; hazır şifre yoktur. Personel silme işlemi, liste ve kullanıcı yönetimi yapamaz.
Giriş ekranı uygulama içindeki yetkileri ayırır; veritabanı dosyası şifreli değildir, dosyaya erişen kişi verileri okuyabilir.

Başlangıçtaki cihaz tipleri ve müdürlükler örnek veridir.

## Çalıştırma

.NET 10 SDK gerekir.

    dotnet run --project KepezDepoTakip

Başka bilgisayarda hiçbir şey kurmadan çalışacak tek dosya üretmek için:

    dotnet publish KepezDepoTakip -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true

Veriler, uygulamanın yanındaki `depo.sqlite` dosyasında tutulur. Yedek almak için bu dosyayı kopyalayın.

## Teşekkür

[CKALEDEPOTAKIP](https://github.com/ozeunal/CKALEDEPOTAKIP) projesinden uyarlanmıştır. Özgün proje, Çanakkale Belediyesi stajında İsmail Umut Ata, Sudenaz Karakoş, Sudenur Ölmez, Emirhan Yıldırım ve proje yöneticisi (ozeunal) tarafından geliştirilmiştir.
