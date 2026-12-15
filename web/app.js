"use strict";

const KEY = "kepezDepo";
const BACKUPS = "kepezDepoYedek";
const STATUSES = ["Depoda", "Zimmetli", "Arızalı", "Hurda"];
const ADMIN = "Yönetici";
const STAFF = "Personel";
const FIELDS = [
  ["serial", "Seri No"], ["brand", "Marka"], ["model", "Model"], ["person", "Zimmetli Personel"],
  ["location", "Lokasyon / Raf"], ["barcode", "Barkod No"], ["specs", "Donanım (CPU, RAM, disk)"], ["note", "Açıklama"]
];

// ---------- veri ----------

const emptyData = () => ({
  nextId: 1,
  types: ["Bilgisayar Kasası", "Dizüstü Bilgisayar", "Monitör", "Yazıcı", "Tarayıcı", "Ağ Cihazı", "Diğer"],
  departments: ["Bilgi İşlem Müdürlüğü", "Destek Hizmetleri Müdürlüğü", "Fen İşleri Müdürlüğü",
    "İmar ve Şehircilik Müdürlüğü", "Mali Hizmetler Müdürlüğü", "Yazı İşleri Müdürlüğü"],
  devices: [], supplies: [], repairs: [], history: [], users: []
});

let data = load();
let user = null;
let page = "Özet";
const filters = { text: "", status: "", department: "" };

function load() {
  const saved = localStorage.getItem(KEY);
  return saved ? JSON.parse(saved) : emptyData();
}

function save() {
  localStorage.setItem(KEY, JSON.stringify(data));
}

// Her açılışta bir kopya alır, en yeni 10 kopyayı tutar.
function autoBackup() {
  const current = localStorage.getItem(KEY);
  if (!current) return;
  const list = JSON.parse(localStorage.getItem(BACKUPS) || "[]");
  if (list[0]?.data === current) return;
  list.unshift({ date: now(), data: current });
  try {
    localStorage.setItem(BACKUPS, JSON.stringify(list.slice(0, 10)));
  } catch {
    localStorage.setItem(BACKUPS, JSON.stringify(list.slice(0, 2)));
  }
}

const pad = n => String(n).padStart(2, "0");
const isoDate = d => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
const today = () => isoDate(new Date());
const now = () => `${today()} ${pad(new Date().getHours())}:${pad(new Date().getMinutes())}`;

function log(item, action, detail = "") {
  data.history.unshift({ date: now(), item, action, detail, user: user.name });
}

function warrantyEnding(device) {
  if (!device.warranty) return false;
  const limit = new Date();
  limit.setDate(limit.getDate() + 30);
  return device.warranty >= today() && device.warranty <= isoDate(limit);
}

async function hash(password, salt) {
  const key = await crypto.subtle.importKey("raw", new TextEncoder().encode(password), "PBKDF2", false, ["deriveBits"]);
  const bits = await crypto.subtle.deriveBits(
    { name: "PBKDF2", hash: "SHA-256", salt: new TextEncoder().encode(salt), iterations: 100000 }, key, 256);
  return Array.from(new Uint8Array(bits), b => b.toString(16).padStart(2, "0")).join("");
}

// ---------- arayüz yardımcıları ----------

// Metinler textContent olarak eklenir; kullanıcı girdisi HTML olarak çalışmaz.
function h(tag, props = {}, ...children) {
  const element = Object.assign(document.createElement(tag), props);
  element.append(...children.flat().filter(c => c !== null && c !== false && c !== undefined));
  return element;
}

const button = (text, onclick, className = "") => h("button", { type: "button", onclick, className }, text);
const $ = id => document.getElementById(id);

function table(headers, rows) {
  return h("div", { className: "table" }, h("table", {},
    h("thead", {}, h("tr", {}, headers.map(t => h("th", {}, t)))),
    h("tbody", {}, rows.length ? rows : h("tr", {}, h("td", { colSpan: headers.length }, "Kayıt yok.")))));
}

const tr = (cells, className = "") => h("tr", { className }, cells.map(c => h("td", {}, c ?? "")));

/** fields: {name, label, type, options, value, required}. onSubmit hata metni döndürürse pencere açık kalır. */
function openForm(title, fields, onSubmit, submitText = "Kaydet") {
  const dialog = $("dialog");
  const error = h("p", { className: "error" });
  const inputs = fields.map(f => {
    const input = f.options
      ? h("select", { name: f.name }, f.options.map(o => h("option", { value: o }, o || "-")))
      : h("input", { name: f.name, type: f.type || "text", required: !!f.required });
    if (f.type === "number") input.min = 0;
    input.value = f.value ?? (f.options ? f.options[0] : "");
    return h("label", {}, f.label, input);
  });
  const form = h("form", {}, h("h3", {}, title), inputs, error,
    h("div", { className: "bar" },
      h("button", { type: "submit", className: "primary" }, submitText),
      button("Vazgeç", () => dialog.close())));
  form.onsubmit = async event => {
    event.preventDefault();
    const values = Object.fromEntries([...new FormData(form)].map(([k, v]) => [k, v.trim()]));
    const message = await onSubmit(values);
    if (message) { error.textContent = message; return; }
    dialog.close();
    save();
    render();
  };
  dialog.replaceChildren(form);
  dialog.showModal();
}

// ---------- giriş ----------

function renderLogin() {
  const firstRun = data.users.length === 0;
  const name = h("input", { placeholder: "Kullanıcı adı", required: true, autocomplete: "username" });
  const password = h("input", { type: "password", placeholder: "Şifre (en az 6 karakter)", required: true, minLength: 6 });
  const error = h("p", { className: "error" });
  const form = h("form", { className: "login" },
    h("h3", {}, firstRun ? "Yönetici hesabı oluştur" : "Giriş"), name, password,
    h("button", { type: "submit", className: "primary" }, firstRun ? "Oluştur" : "Giriş yap"), error,
    h("hr"),
    h("p", { className: "hint" }, firstRun
      ? "Sunum için: tek tıkla demo hesabı ve örnek veri hazırlar (kullanıcı: demo, şifre: demo1234)."
      : "Şifreni hatırlamıyorsan: bu tarayıcıdaki tüm veriyi siler ve demo hesabıyla yeniden başlar (kullanıcı: demo, şifre: demo1234)."),
    button(firstRun ? "Demo verisiyle başla" : "Sıfırla ve demo ile başla", async () => {
      if (!firstRun && !confirm("Bu tarayıcıdaki tüm kayıtlar silinecek. Devam edilsin mi?")) return;
      data = emptyData();
      await addUser("demo", "demo1234", ADMIN);
      user = data.users[0];
      page = "Özet";
      loadSample();
    }, firstRun ? "primary" : ""),
    h("p", { className: "hint" }, "Sürüm 3"));
  form.onsubmit = async event => {
    event.preventDefault();
    if (firstRun) await addUser(name.value.trim(), password.value, ADMIN);
    const found = data.users.find(u => u.name === name.value.trim());
    if (!found || found.hash !== await hash(password.value, found.salt)) {
      error.textContent = "Kullanıcı adı veya şifre yanlış.";
      return;
    }
    user = found;
    page = "Özet";
    render();
  };
  $("who").replaceChildren();
  $("nav").replaceChildren();
  $("main").replaceChildren(form);
}

async function addUser(name, password, role) {
  const salt = crypto.randomUUID();
  data.users.push({ id: data.nextId++, name, role, salt, hash: await hash(password, salt) });
  save();
}

// ---------- sayfalar ----------

const pages = {
  "Özet": renderDashboard,
  "Cihazlar": renderDevices,
  "Sarf Stok": renderSupplies,
  "Geçmiş": renderHistory,
  "Ayarlar": renderSettings
};

function render() {
  if (!user) return renderLogin();
  $("who").replaceChildren(`${user.name} (${user.role}) `, button("Çıkış", () => { user = null; render(); }));
  $("nav").replaceChildren(...Object.keys(pages).map(name =>
    button(name, () => { page = name; render(); }, name === page ? "active" : "")));
  $("main").replaceChildren();
  pages[page]($("main"));
}

function renderDashboard(main) {
  const count = status => data.devices.filter(d => d.status === status).length;
  const cards = [
    ["Toplam Cihaz", data.devices.length, "#2b6ca3"], ["Depoda", count("Depoda"), "#2e7d4f"],
    ["Zimmetli", count("Zimmetli"), "#5b4b9e"], ["Arızalı", count("Arızalı"), "#a4161a"],
    ["Azalan Sarf", data.supplies.filter(s => s.quantity <= s.critical).length, "#c2610c"],
    ["Garantisi Bitiyor", data.devices.filter(warrantyEnding).length, "#8a6d0b"]
  ].map(([title, value, color]) => {
    const card = h("div", { className: "card" }, h("b", {}, String(value)), title);
    card.style.background = color;
    return card;
  });

  const groups = {};
  data.devices.forEach(d => {
    const key = d.department || "Belirtilmemiş";
    groups[key] = (groups[key] || 0) + 1;
  });
  const sorted = Object.entries(groups).sort((a, b) => b[1] - a[1]);
  const bars = sorted.map(([name, value]) => {
    const fill = h("div", { className: "fill" });
    fill.style.width = `${(value / sorted[0][1]) * 100}%`;
    return h("div", { className: "row" }, h("span", {}, name), h("div", {}, fill), h("span", {}, String(value)));
  });

  main.append(h("div", { className: "cards" }, cards),
    h("div", { className: "chart" }, h("h3", {}, "Müdürlüklere göre cihaz sayısı"),
      bars.length ? bars : h("p", {}, "Henüz cihaz yok.")));
  if (user.role === ADMIN && !data.devices.length && !data.supplies.length)
    main.append(h("div", { className: "bar" }, button("Sunum için örnek veri yükle", loadSample)));
}

function filteredDevices() {
  const text = filters.text.toLocaleLowerCase("tr");
  return data.devices.filter(d =>
    (!filters.status || d.status === filters.status) &&
    (!filters.department || d.department === filters.department) &&
    (!text || [d.type, d.department, ...FIELDS.map(f => d[f[0]])].join(" ").toLocaleLowerCase("tr").includes(text)));
}

function renderDevices(main) {
  const list = h("div");
  const draw = () => list.replaceChildren(table(
    ["Seri No", "Cihaz Tipi", "Marka / Model", "Durum", "Müdürlük", "Personel", "Garanti", "İşlemler"],
    filteredDevices().map(d => tr([
      d.serial, d.type, `${d.brand} ${d.model}`, d.status, d.department, d.person, d.warranty,
      h("div", { className: "bar" },
        button("Düzenle", () => editDevice(d)),
        button("Arıza", () => showRepairs(d)),
        button("Etiket", () => printLabels([d])),
        d.status === "Zimmetli" && button("Tutanak", () => printReport(d, false)),
        d.person && button("İade", () => returnDevice(d)),
        user.role === ADMIN && button("Sil", () => deleteDevice(d), "danger"))
    ], warrantyEnding(d) ? "low" : ""))));

  const select = (key, all, options) => {
    const element = h("select", {}, h("option", { value: "" }, all), options.map(o => h("option", { value: o }, o)));
    element.value = filters[key];
    element.onchange = () => { filters[key] = element.value; draw(); };
    return element;
  };
  const search = h("input", { placeholder: "Ara: seri no, marka, personel...", value: filters.text });
  search.oninput = () => { filters.text = search.value; draw(); };

  main.append(h("div", { className: "bar" },
    button("+ Cihaz Ekle", () => editDevice(null), "primary"), search,
    select("status", "Tüm durumlar", STATUSES), select("department", "Tüm müdürlükler", data.departments),
    button("Etiketleri Yazdır", () => printLabels(filteredDevices())),
    button("Excel'e Aktar", exportCsv)), list);
  draw();
}

function editDevice(device) {
  const value = key => device?.[key] ?? "";
  openForm(device ? "Cihaz Güncelle" : "Yeni Cihaz", [
    { name: "type", label: "Cihaz Tipi", options: data.types, value: device?.type },
    { name: "status", label: "Durum", options: STATUSES, value: device?.status },
    { name: "department", label: "Müdürlük", options: ["", ...data.departments], value: value("department") },
    { name: "warranty", label: "Garanti Bitişi", type: "date", value: value("warranty") },
    ...FIELDS.map(([name, label]) => ({ name, label, value: value(name), required: name === "serial" }))
  ], values => {
    if (!values.serial) return "Seri no zorunlu.";
    if (data.devices.some(d => d.serial === values.serial && d.id !== device?.id)) return "Bu seri numarası zaten kayıtlı.";
    if (values.status === "Zimmetli" && !values.person) return "Zimmetli cihaz için personel adı yazın.";
    if (device) Object.assign(device, values);
    else data.devices.unshift({ id: data.nextId++, ...values });
    log(values.serial, device ? "Güncellendi" : "Eklendi", `Durum: ${values.status}, Personel: ${values.person || "-"}`);
  });
}

function deleteDevice(device) {
  if (!confirm(`${device.serial} silinsin mi?`)) return;
  data.devices = data.devices.filter(d => d.id !== device.id);
  data.repairs = data.repairs.filter(r => r.deviceId !== device.id);
  log(device.serial, "Silindi");
  save();
  render();
}

function returnDevice(device) {
  if (!confirm(`Cihaz ${device.person} adlı kişiden iade alınsın mı?`)) return;
  const before = { ...device };
  log(device.serial, "İade alındı", `Personel: ${device.person}`);
  device.person = "";
  if (device.status === "Zimmetli") device.status = "Depoda";
  save();
  render();
  printReport(before, true);
}

function printReport(device, isReturn) {
  const title = isReturn ? "Zimmet İade Tutanağı" : "Zimmet Tutanağı";
  const statement = isReturn
    ? `Aşağıda bilgileri yazılı cihaz, ${device.person} adlı personelden iade alınmıştır.`
    : `Aşağıda bilgileri yazılı cihaz, ${device.person} adlı personele teslim edilmiştir. Teslim alan, cihazı görevinde kullanacağını ve istendiğinde iade edeceğini kabul eder.`;
  const signature = (role, name) => h("div", {}, h("b", {}, role), h("br"), name, h("br"), "İmza:");
  const logo = () => $("logo").hidden ? null : h("img", { src: "logo.png", alt: "", height: 80 });
  const content = () => [
    logo(), h("h3", {}, "ANTALYA KEPEZ BELEDİYESİ"), h("h2", {}, title),
    h("p", {}, `Tarih: ${new Date().toLocaleDateString("tr-TR")}`), h("p", {}, statement),
    h("table", {}, [["Müdürlük", device.department], ["Cihaz Tipi", device.type], ["Marka", device.brand],
      ["Model", device.model], ["Seri No", device.serial], ["Açıklama", device.note]]
      .map(([k, v]) => h("tr", {}, h("th", {}, k), h("td", {}, v || "")))),
    h("div", { className: "signatures" },
      signature(isReturn ? "Teslim Alan" : "Teslim Eden", user.name),
      signature(isReturn ? "Teslim Eden" : "Teslim Alan", device.person))
  ];
  $("print").replaceChildren(...content());
  $("dialog").replaceChildren(...content(), h("div", { className: "bar" },
    button("Yazdır / PDF", () => window.print(), "primary"), button("Kapat", () => $("dialog").close())));
  $("dialog").showModal();
}

// Cihazın üstüne ya da rafa yapıştırılacak etiketler.
function printLabels(devices) {
  if (!devices.length) return alert("Yazdırılacak cihaz yok.");
  const labels = () => h("div", { className: "labels" }, devices.map(d => h("div", { className: "label" },
    h("small", {}, "KEPEZ DEPO TAKİP"), h("b", {}, d.serial), h("span", {}, d.type),
    h("span", {}, [d.brand, d.model].filter(Boolean).join(" ")),
    h("span", {}, `Raf: ${d.location || "-"}`), h("span", {}, d.department || ""))));
  $("print").replaceChildren(labels());
  $("dialog").replaceChildren(h("h3", {}, `Etiketler (${devices.length})`), labels(), h("div", { className: "bar" },
    button("Yazdır / PDF", () => window.print(), "primary"), button("Kapat", () => $("dialog").close())));
  $("dialog").showModal();
}

function showRepairs(device) {
  const repairs = data.repairs.filter(r => r.deviceId === device.id);
  const open = repairs.find(r => !r.returned);
  const act = (title, label, apply) => openForm(title, [{ name: "text", label, required: true }], v => {
    if (!v.text) return "Açıklama yazın.";
    apply(v.text);
  });
  const actions = [];
  if (!open) actions.push(button("Arıza Aç", () => act("Arıza kaydı", "Arıza nedir?", text => {
    data.repairs.unshift({ deviceId: device.id, date: today(), fault: text, sent: "", returned: "", work: "" });
    device.status = "Arızalı";
    log(device.serial, "Arıza kaydı", text);
  }), "primary"));
  if (open && !open.sent) actions.push(button("Servise Gönder", () => {
    open.sent = today();
    log(device.serial, "Servise gönderildi");
    save();
    showRepairs(device);
  }));
  if (open) actions.push(button("Onarım Bitti", () => act("Onarım", "Yapılan işlem", text => {
    open.returned = today();
    open.work = text;
    device.status = device.person ? "Zimmetli" : "Depoda";
    log(device.serial, "Onarım bitti", text);
  }), "primary"));

  const dialog = $("dialog");
  dialog.replaceChildren(h("h3", {}, `Arıza ve Bakım - ${device.serial}`),
    table(["Arıza Tarihi", "Arıza", "Servise Gidiş", "Bitiş", "Yapılan İşlem"],
      repairs.map(r => tr([r.date, r.fault, r.sent, r.returned, r.work]))),
    h("div", { className: "bar" }, actions, button("Kapat", () => { dialog.close(); render(); })));
  if (!dialog.open) dialog.showModal();
}

function renderSupplies(main) {
  const move = (supply, direction) => openForm(`${supply.name}: stok ${direction > 0 ? "girişi" : "çıkışı"}`, [
    { name: "amount", label: "Miktar", type: "number", value: 1, required: true },
    { name: "note", label: "Kime / neden (isteğe bağlı)" }
  ], v => {
    const amount = Number(v.amount);
    if (!Number.isInteger(amount) || amount < 1) return "Miktar 1 veya daha büyük tam sayı olmalı.";
    if (supply.quantity + direction * amount < 0) return "Stokta bu kadar yok.";
    supply.quantity += direction * amount;
    log(supply.name, direction > 0 ? "Stok girişi" : "Stok çıkışı", `Adet: ${amount}${v.note ? ", " + v.note : ""}`);
  });

  const add = () => openForm("Yeni Malzeme", [
    { name: "name", label: "Malzeme adı", required: true },
    { name: "quantity", label: "Adet", type: "number", value: 0, required: true },
    { name: "critical", label: "Kritik seviye", type: "number", value: 5, required: true }
  ], v => {
    if (!v.name) return "Ad yazın.";
    if (data.supplies.some(s => s.name === v.name)) return "Bu malzeme zaten kayıtlı.";
    data.supplies.push({ id: data.nextId++, name: v.name, quantity: Number(v.quantity), critical: Number(v.critical) });
    log(v.name, "Malzeme eklendi", `Adet: ${v.quantity}`);
  });

  const remove = supply => {
    if (!confirm(`${supply.name} silinsin mi?`)) return;
    data.supplies = data.supplies.filter(s => s.id !== supply.id);
    log(supply.name, "Malzeme silindi");
    save();
    render();
  };

  main.append(h("div", { className: "bar" }, button("+ Malzeme Ekle", add, "primary")),
    table(["Malzeme", "Adet", "Kritik Seviye", "İşlemler"], data.supplies.map(s => tr([
      s.name, String(s.quantity), String(s.critical),
      h("div", { className: "bar" },
        button("Giriş (+)", () => move(s, 1)), button("Çıkış (-)", () => move(s, -1)),
        user.role === ADMIN && button("Sil", () => remove(s), "danger"))
    ], s.quantity <= s.critical ? "low" : ""))));
}

function renderHistory(main) {
  main.append(table(["Tarih", "Seri No / Malzeme", "İşlem", "Ayrıntı", "Kullanıcı"],
    data.history.map(x => tr([x.date, x.item, x.action, x.detail, x.user]))));
}

function renderSettings(main) {
  if (user.role !== ADMIN) {
    main.append(h("p", {}, "Bu sayfayı yalnızca yönetici kullanabilir."));
    return;
  }
  const listEditor = (title, key, deviceKey) => [
    h("h3", {}, title),
    h("div", { className: "bar" }, button("+ Ekle", () => openForm(title, [{ name: "name", label: "Ad", required: true }], v => {
      if (!v.name) return "Ad yazın.";
      if (data[key].includes(v.name)) return "Bu kayıt zaten var.";
      data[key].push(v.name);
    }))),
    table(["Ad", ""], data[key].map(name => tr([name, button("Sil", () => {
      if (data.devices.some(d => d[deviceKey] === name)) return alert("Bu kayıt bir cihazda kullanılıyor.");
      if (!confirm(`${name} silinsin mi?`)) return;
      data[key] = data[key].filter(n => n !== name);
      save();
      render();
    }, "danger")])))
  ];

  const newUser = () => openForm("Yeni Kullanıcı", [
    { name: "name", label: "Kullanıcı adı", required: true },
    { name: "password", label: "Şifre (en az 6 karakter)", type: "password", required: true },
    { name: "role", label: "Rol", options: [STAFF, ADMIN] }
  ], async v => {
    if (!v.name || v.password.length < 6) return "Ad yazın; şifre en az 6 karakter olsun.";
    if (data.users.some(u => u.name === v.name)) return "Bu kullanıcı adı zaten var.";
    await addUser(v.name, v.password, v.role);
  });

  const file = h("input", { type: "file", accept: ".json" });
  file.onchange = async () => {
    try {
      const restored = JSON.parse(await file.files[0].text());
      if (!Object.keys(emptyData()).every(k => k in restored) || !restored.users.length) throw new Error();
      if (!confirm("Mevcut veriler bu yedekle değiştirilsin mi?")) return;
      data = restored;
      save();
      user = null;
      render();
    } catch {
      alert("Bu dosya geçerli bir yedek değil.");
    }
  };

  main.append(
    h("h3", {}, "Kullanıcılar"), h("div", { className: "bar" }, button("+ Kullanıcı Ekle", newUser)),
    table(["Ad", "Rol", ""], data.users.map(u => tr([u.name, u.role, u.id !== user.id && button("Sil", () => {
      if (!confirm(`${u.name} silinsin mi?`)) return;
      data.users = data.users.filter(x => x.id !== u.id);
      save();
      render();
    }, "danger")]))),
    ...listEditor("Cihaz Tipleri", "types", "type"),
    ...listEditor("Müdürlükler", "departments", "department"),
    h("h3", {}, "Yedek"),
    h("div", { className: "bar" },
      button("Yedeği indir", () => download(`depo-yedek-${today()}.json`, JSON.stringify(data), "application/json")),
      h("span", {}, "Yedekten geri yükle:"), file));
}

// ---------- dışa aktarma ve örnek veri ----------

function download(name, content, type) {
  const link = h("a", { href: URL.createObjectURL(new Blob([content], { type })), download: name });
  link.click();
  URL.revokeObjectURL(link.href);
}

function exportCsv() {
  // Excel'in hücreyi formül olarak çalıştırmasını engelle.
  const cell = value => {
    let text = String(value ?? "");
    if (/^[=+\-@]/.test(text)) text = "'" + text;
    return `"${text.replaceAll('"', '""')}"`;
  };
  const columns = [["type", "Cihaz Tipi"], ["status", "Durum"], ["department", "Müdürlük"], ["warranty", "Garanti Bitişi"], ...FIELDS];
  const lines = [columns.map(c => cell(c[1])), ...filteredDevices().map(d => columns.map(c => cell(d[c[0]])))];
  download(`depo-${today()}.csv`, "﻿" + lines.map(l => l.join(";")).join("\r\n"), "text/csv;charset=utf-8");
}

// Gerçek kişi veya cihaz içermeyen, uydurma sunum verisi (marka adları genel donanım örneğidir).
function loadSample() {
  const day = n => { const d = new Date(); d.setDate(d.getDate() + n); return isoDate(d); };
  const dev = (serial, type, status, dep, person, brand, model, location, specs, warranty = "", note = "") => ({
    id: data.nextId++, serial, type: data.types[type], status, department: data.departments[dep] ?? "", person,
    brand, model, location, barcode: "", specs, note, warranty
  });
  data.devices = [
    dev("KPZ-PC-001", 0, "Zimmetli", 0, "Ayşe K.", "Dell", "OptiPlex 3080", "Bilgi İşlem, 2. kat", "i5, 16 GB RAM, 512 GB SSD", day(400)),
    dev("KPZ-PC-002", 0, "Zimmetli", 4, "Mehmet D.", "HP", "ProDesk 400 G7", "Mali Hizmetler, 1. kat", "i5, 8 GB RAM, 256 GB SSD", day(20)),
    dev("KPZ-NB-003", 1, "Zimmetli", 2, "Fatma S.", "Lenovo", "ThinkPad E14", "Fen İşleri, saha ofisi", "i7, 16 GB RAM, 512 GB SSD", day(250)),
    dev("KPZ-NB-004", 1, "Depoda", 0, "", "Asus", "ExpertBook B1", "Depo A / Raf 2", "i5, 8 GB RAM, 256 GB SSD", day(600)),
    dev("KPZ-MN-005", 2, "Depoda", 0, "", "Philips", "243V7 24 inç", "Depo A / Raf 1", "", day(-40)),
    dev("KPZ-MN-006", 2, "Zimmetli", 5, "Ali R.", "LG", "24MK430H", "Yazı İşleri, 3. kat", "", day(300)),
    dev("KPZ-YZ-007", 3, "Arızalı", 2, "", "Brother", "HL-L2350DW", "Fen İşleri, 1. kat", "Lazer, ağ bağlantılı", day(-10), "Kağıt sıkıştırıyor"),
    dev("KPZ-YZ-008", 3, "Zimmetli", 1, "Zeynep T.", "HP", "LaserJet Pro M404", "Destek Hizmetleri, zemin kat", "Lazer, ağ bağlantılı", day(150)),
    dev("KPZ-TR-009", 4, "Depoda", 3, "", "Canon", "LiDE 300", "Depo A / Raf 3", "", ""),
    dev("KPZ-AG-010", 5, "Depoda", 0, "", "TP-Link", "TL-SG1024 Switch", "Depo B / Raf 1", "24 port", day(700))
  ];
  data.repairs = [
    { deviceId: data.devices[6].id, date: day(-3), fault: "Kağıt sıkıştırıyor", sent: day(-2), returned: "", work: "" }
  ];
  data.supplies = [
    { id: data.nextId++, name: "Toner (HL-L2350)", quantity: 3, critical: 5 },
    { id: data.nextId++, name: "Ağ kablosu (Cat6)", quantity: 40, critical: 10 },
    { id: data.nextId++, name: "Mouse", quantity: 12, critical: 5 },
    { id: data.nextId++, name: "Klavye", quantity: 8, critical: 4 }
  ];
  const entry = (n, hour, item, action, detail) =>
    ({ date: `${day(-n)} ${hour}`, item, action, detail, user: user.name });
  data.history = [
    entry(0, "09:40", "-", "Örnek veri yüklendi", ""),
    entry(1, "15:20", "KPZ-YZ-007", "Arıza kaydı açıldı", "Kağıt sıkıştırıyor"),
    entry(2, "11:05", "KPZ-NB-003", "Zimmetlendi", "Fatma S."),
    entry(3, "14:30", "Toner (HL-L2350)", "Stok çıkışı", "2 adet"),
    entry(5, "10:15", "KPZ-PC-002", "Zimmetlendi", "Mehmet D."),
    entry(7, "16:45", "KPZ-NB-004", "Cihaz eklendi", "Depo A / Raf 2"),
    entry(9, "09:20", "KPZ-PC-001", "Zimmetlendi", "Ayşe K.")
  ];
  save();
  render();
}

// logo.png klasöre konursa başlıkta ve tutanakta görünür; yoksa gizli kalır.
function showLogo() {
  if ($("logo").naturalWidth) $("logo").hidden = false;
}
$("logo").onload = showLogo;
showLogo();

autoBackup();
render();
