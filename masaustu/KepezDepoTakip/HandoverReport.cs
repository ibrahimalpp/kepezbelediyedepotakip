using System.Data;
using System.Diagnostics;
using System.Net;
using System.Text;

namespace KepezDepoTakip;

/// <summary>Zimmet tutanağını HTML olarak hazırlar; tarayıcıdan yazdırılır veya PDF kaydedilir.</summary>
internal static class HandoverReport
{
    public static void Open(DataRow device, string preparedBy, bool isReturn)
    {
        static string E(object? value) => WebUtility.HtmlEncode(value?.ToString() ?? "");

        var rows = new StringBuilder();
        foreach (var column in new[] { "Cihaz Tipi", "Marka", "Model", "Seri No", "Barkod No", "Açıklama" })
            rows.Append($"<tr><th>{E(column)}</th><td>{E(device[column])}</td></tr>");

        var title = isReturn ? "Zimmet İade Tutanağı" : "Zimmet Tutanağı";
        var person = E(device["Zimmetli Personel"]);
        var statement = isReturn
            ? $"Aşağıda bilgileri yazılı cihaz, <b>{person}</b> adlı personelden iade alınmıştır."
            : $"Aşağıda bilgileri yazılı cihaz, <b>{person}</b> adlı personele teslim edilmiştir. " +
              "Teslim alan, cihazı görevinde kullanacağını ve istendiğinde iade edeceğini kabul eder.";

        var html = $$"""
            <!DOCTYPE html>
            <html lang="tr"><head><meta charset="utf-8"><title>{{title}}</title>
            <style>
              body { font-family: Arial, sans-serif; max-width: 700px; margin: 40px auto; }
              h1, h2 { text-align: center; }
              table { width: 100%; border-collapse: collapse; margin: 20px 0; }
              th, td { border: 1px solid #000; padding: 8px; text-align: left; }
              th { width: 30%; }
              .signatures { display: flex; justify-content: space-between; margin-top: 60px; text-align: center; }
              .signatures div { width: 40%; line-height: 2.2; }
            </style></head><body>
            <h2>ANTALYA KEPEZ BELEDİYESİ</h2>
            <h1>{{title}}</h1>
            <p>Tarih: {{DateTime.Now:dd.MM.yyyy}}</p>
            <p>{{statement}}</p>
            <p>Müdürlük: {{E(device["Müdürlük"])}}</p>
            <table>{{rows}}</table>
            <div class="signatures">
              <div><b>{{(isReturn ? "Teslim Alan" : "Teslim Eden")}}</b><br>{{E(preparedBy)}}<br>İmza:</div>
              <div><b>{{(isReturn ? "Teslim Eden" : "Teslim Alan")}}</b><br>{{person}}<br>İmza:</div>
            </div>
            </body></html>
            """;

        var path = Path.Combine(Path.GetTempPath(), $"zimmet-{Guid.NewGuid():N}.html");
        File.WriteAllText(path, html, Encoding.UTF8);
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
}
