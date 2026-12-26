(() => {
    "use strict";
    const el = id => document.getElementById(id);
    const form = el("settings");
    const base = form.dataset.base;
    const fmt = n => n.toLocaleString("tr-TR");
    const set = (id, value) => el(id).textContent = value;
    const states = {
        Queued: "Sırada", Running: "Üretiliyor", Cancelling: "İptal ediliyor",
        Completed: "Tamamlandı", CompletedWithErrors: "Hatalı belgeler var",
        Failed: "Başarısız", Cancelled: "İptal edildi", Interrupted: "Yarım kaldı"
    };
    let job = form.dataset.job;
    let timer;

    function alertUser(message) {
        set("alert", message);
        el("alert").hidden = !message;
    }

    function updatePlan() {
        for (const slider of document.querySelectorAll(".slider input[type=range]")) {
            slider.parentElement.querySelector("output").value = "%" + slider.value;
            slider.style.setProperty("--value", slider.value + "%");
        }
        const count = Number(el("Count").value);
        const weights = ["Train", "Validation", "Test"].map(id => Number(el(id).value));
        const sum = weights.reduce((a, b) => a + b, 0);
        const valid = sum === 100 && weights.every(x => x >= 0 && x <= 100);
        set("total", "Toplam %" + sum);
        el("total").classList.toggle("invalid", !valid);
        set("splitNote", valid ? "Her müşteri ve şablon ailesi tek bir bölümde yer alır."
            : "Toplu üretim için oranların toplamı %100 olmalı.");
        const amounts = weights.map(x => Math.floor(x * count / 100));
        if (valid) {
            const rest = count - amounts.reduce((a, b) => a + b, 0);
            const order = [0, 1, 2].sort((a, b) => weights[b] * count % 100 - weights[a] * count % 100);
            order.slice(0, rest).forEach(i => amounts[i]++);
        }
        document.querySelectorAll(".splitbar i").forEach((bar, i) => bar.style.flexGrow = Math.max(0, weights[i]));
        document.querySelectorAll(".ratios small").forEach((note, i) =>
            note.textContent = valid ? fmt(amounts[i]) + " belge" : "");
        if (!job) {
            set("target", fmt(count));
            set("remaining", fmt(count));
        }
    }

    form.addEventListener("input", updatePlan);
    el("defaults").onclick = () => {
        const values = { Count: el("Count").max, Seed: 42, MinItems: 1, MaxItems: 150, StockCount: 5000,
            CustomerCount: 100, Layout: "Mixed", Language: "Mixed", LabelFormat: "Json", Noise: 15, Merge: 20, MissingHeader: 10,
            Train: 80, Validation: 10, Test: 10 };
        for (const [id, value] of Object.entries(values)) el(id).value = value;
        updatePlan();
        alertUser("");
    };

    function busy(active) {
        el("inputs").disabled = el("split").disabled = el("destination").disabled = active;
        el("preview").hidden = el("start").hidden = active;
        el("cancel").hidden = !active;
    }

    function render(s) {
        busy(s.active);
        el("cancel").disabled = s.state === "Cancelling";
        set("state", states[s.state]);
        set("jobTitle", s.active ? (s.preview ? "Deneme" : "Üretim durumu") : (s.preview ? "Son deneme" : "Son üretim"));
        el("state").classList.toggle("invalid", s.failed > 0 || s.state === "Failed");
        set("completed", fmt(s.completed));
        set("valid", fmt(s.completed));
        set("target", fmt(s.target));
        set("remaining", fmt(s.remaining));
        set("failed", fmt(s.failed));
        el("progress").max = s.target;
        el("progress").value = s.completed + s.failed;
        set("message", s.error || (s.active ? "Tarayıcıyı kapatabilirsiniz. Üretim için uygulama açık kalmalı."
            : s.state === "Cancelled" ? "Üretim durduruldu. Doğrulanan dosyalar korundu."
            : s.state === "Interrupted" ? "Uygulama kapandı. Mevcut dosya çiftleri yeniden kontrol edildi."
            : s.preview ? "Deneme doğrulandı. Hücreleri ve etiketlerini inceleyebilirsiniz."
            : "Dosyalar Exceller ve Etiketler klasörlerine kaydedildi."));
        el("links").hidden = s.active || !s.directory;
        el("location").hidden = !s.directory;
        set("path", s.directory || "");
        const preview = s.preview && s.completed === 1;
        el("inspect").hidden = el("excel").hidden = el("labels").hidden = !preview;
        el("manifest").hidden = s.state === "Failed" && !s.completed && !s.failed;
        for (const key of ["excel", "labels", "manifest", "erp"])
            el(key).href = base + "Download/" + s.id + "?kind=" + key;
    }

    async function poll() {
        clearTimeout(timer);
        try {
            const response = await fetch(base + "Status/" + job);
            if (response.status === 404) {
                busy(false);
                alertUser("İş bulunamadı. Uygulama yeniden başladıysa sayfayı yenileyin.");
                return;
            }
            if (!response.ok) throw new Error();
            const status = await response.json();
            render(status);
            if (status.active) timer = setTimeout(poll, 750);
        } catch {
            alertUser("Durum alınamadı. Bağlantı yeniden deneniyor.");
            timer = setTimeout(poll, 3000);
        }
    }

    function postData(values) {
        const data = new FormData();
        data.set("__RequestVerificationToken", form.elements.__RequestVerificationToken.value);
        for (const [key, value] of Object.entries(values)) data.set(key, value);
        return data;
    }

    const picker = el("folderPicker");
    let folder;
    let navigation = 0;
    async function browse(path) {
        const id = ++navigation;
        el("choose").disabled = true;
        el("up").hidden = !path;
        set("currentFolder", path || "Bu bilgisayar");
        set("subfolders", "Klasörler okunuyor…");
        try {
            const response = await fetch(base + "Folders", { method: "POST", body: postData({ path }) });
            const result = await response.json();
            if (id !== navigation) return;
            if (!response.ok) throw new Error(result.error || "Klasör okunamadı.");
            folder = result;
            el("choose").disabled = !folder.current;
            set("currentFolder", folder.current || "Bu bilgisayar");
            const list = el("subfolders");
            list.replaceChildren();
            for (const child of folder.folders) {
                const button = document.createElement("button");
                button.type = "button";
                button.textContent = child.name;
                button.onclick = () => browse(child.path);
                list.append(button);
            }
            if (!list.childElementCount) list.textContent = "Alt klasör yok. Bu klasörü seçebilirsiniz.";
            list.scrollTop = 0;
        } catch (error) {
            if (id === navigation) {
                el("up").hidden = true;
                set("subfolders", error.message);
            }
        }
    }

    el("browse").onclick = () => {
        picker.showModal();
        browse(el("directory").value.trim());
    };
    el("drives").onclick = () => browse("");
    el("up").onclick = () => browse(folder?.parent || "");
    el("dismissFolder").onclick = () => picker.close();
    el("choose").onclick = () => {
        el("directory").value = folder.current;
        picker.close();
        alertUser("");
    };

    const confirmation = el("confirmation");
    let ticket;
    function size(bytes) {
        const units = ["B", "KB", "MB", "GB", "TB"];
        let i = 0;
        while (bytes >= 1000 && i < units.length - 1) { bytes /= 1000; i++; }
        return bytes.toLocaleString("tr-TR", { maximumFractionDigits: 2 }) + " " + units[i];
    }
    function checking(active) {
        el("start").disabled = el("preview").disabled = active;
        el("inputs").disabled = el("split").disabled = el("destination").disabled = active;
        set("start", active ? "Hesaplanıyor…" : "Boyutu hesapla");
    }

    form.addEventListener("submit", async event => {
        event.preventDefault();
        if (el("start").disabled || el("start").hidden) return;
        const data = new FormData(form);
        data.set("Preview", String(event.submitter?.value === "preview"));
        alertUser("");
        checking(true);
        try {
            const response = await fetch(base + "Estimate", { method: "POST", body: data });
            const result = await response.json();
            if (result.jobId) {
                checking(false);
                job = result.jobId;
                busy(true);
                return poll();
            }
            if (!response.ok) throw new Error(result.error || "Boyut hesaplanamadı.");
            const estimate = result.estimate;
            ticket = result.ticket ?? null;
            set("fileCount", fmt(result.count) + " sipariş (.xlsx) ve " + fmt(result.count) + " etiket dosyası (" + result.labelExtension + ") oluşturulacak.");
            set("selectedPath", result.directory);
            for (const key of ["orderBytes", "labelBytes", "estimatedBytes", "requiredBytes", "availableBytes"])
                set(key, size(estimate[key]));
            el("warning").classList.toggle("invalid", !estimate.enoughSpace);
            set("warning", estimate.enoughSpace
                ? "Gerçek boyut, kalem sayısına göre değişebilir. Gereken alana %20 pay ve dosya sistemi için ek alan dahildir."
                : "Boş alan yetersiz. Daha az belge veya başka bir sürücü seçin.");
            el("accept").disabled = !ticket;
            confirmation.showModal();
        } catch (error) {
            checking(false);
            alertUser(error.message);
        }
    });
    el("decline").onclick = () => confirmation.close();
    confirmation.onclose = () => {
        if (ticket !== undefined) {
            ticket = undefined;
            checking(false);
        }
    };
    el("accept").onclick = async () => {
        if (!ticket) return;
        const body = postData({ ticket, confirmed: true });
        ticket = undefined;
        confirmation.close();
        checking(false);
        busy(true);
        el("cancel").disabled = true;
        try {
            const response = await fetch(form.action, { method: "POST", body });
            const result = await response.json();
            if (!result.jobId) throw new Error(result.error || "Üretim başlatılamadı.");
            job = result.jobId;
            await poll();
        } catch (error) {
            busy(false);
            alertUser(error.message);
        }
    };

    el("cancel").onclick = async () => {
        el("cancel").disabled = true;
        try {
            const response = await fetch(base + "Cancel/" + job, { method: "POST", body: new FormData(form) });
            if (!response.ok) throw new Error();
        } catch {
            el("cancel").disabled = false;
            alertUser("İptal isteği gönderilemedi.");
        }
    };

    function columnName(number) {
        let name = "";
        while (number > 0) {
            number--;
            name = String.fromCharCode(65 + number % 26) + name;
            number = Math.floor(number / 26);
        }
        return name;
    }

    function showSheet(sheet) {
        const table = el("cells");
        table.replaceChildren();
        set("cellInfo", "Etiketini görmek için dolu bir hücre seçin.");
        const byAddress = new Map(sheet.cells.map(cell => [cell.cell, cell]));
        const column = address => address.match(/[A-Z]+/)[0].split("").reduce((n, c) => n * 26 + c.charCodeAt(0) - 64, 0);
        const rows = Math.max(...sheet.cells.map(c => Number(c.cell.match(/\d+/)[0])));
        const cols = Math.max(...sheet.cells.map(c => column(c.merge_range?.split(":")[1] || c.cell)));
        const header = table.insertRow();
        header.insertCell();
        for (let col = 1; col <= cols; col++) header.insertCell().textContent = columnName(col);
        for (let r = 1; r <= rows; r++) {
            const row = table.insertRow();
            row.insertCell().textContent = r;
            for (let col = 1; col <= cols; col++) {
                const td = row.insertCell();
                const cell = byAddress.get(columnName(col) + r);
                if (!cell) continue;
                if (cell.merge_range) {
                    td.colSpan = column(cell.merge_range.split(":")[1]) - col + 1;
                    col += td.colSpan - 1;
                }
                const button = document.createElement("button");
                button.textContent = typeof cell.value === "number"
                    ? cell.value.toLocaleString("tr-TR", { minimumFractionDigits: 2 }) : cell.value;
                button.title = cell.label;
                td.classList.toggle("caption", cell.label === "HEADER");
                button.onclick = () => set("cellInfo", [cell.merge_range || cell.cell, cell.label, cell.record_id].filter(Boolean).join("  /  "));
                td.append(button);
            }
        }
        table.parentElement.scrollTo(0, 0);
    }

    el("inspect").onclick = async () => {
        try {
            const response = await fetch(base + "Preview/" + job);
            const { sheets } = await response.json();
            const menu = el("sheet");
            menu.replaceChildren(...sheets.map((sheet, i) => new Option(sheet.name, i)));
            menu.onchange = () => showSheet(sheets[menu.value]);
            showSheet(sheets[0]);
            el("viewer").showModal();
        } catch {
            alertUser("Önizleme yüklenemedi. Dosyanın yerinde olduğundan emin olun.");
        }
    };
    el("close").onclick = () => el("viewer").close();
    updatePlan();
    if (job) {
        busy(true);
        poll();
    }
})();
