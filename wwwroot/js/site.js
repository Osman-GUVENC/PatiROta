document.querySelectorAll("form[data-confirm]").forEach(form => {
    form.addEventListener("submit", event => {
        if (!window.confirm("Bu kayıt silinsin mi?")) event.preventDefault();
    });
});

const register = document.querySelector("form[data-register]");
if (register) {
    const password = register.querySelector("#Password");
    const confirm = register.querySelector("#ConfirmPassword");
    const validate = () => confirm.setCustomValidity(password.value === confirm.value ? "" : "Şifreler eşleşmiyor.");
    password.addEventListener("input", validate);
    confirm.addEventListener("input", validate);
}

document.querySelectorAll("[data-decimal]").forEach(input => {
    input.addEventListener("input", () => {
        const value = Number(input.value.replace(",", "."));
        input.setCustomValidity(input.value && Number.isFinite(value) &&
            (value < Number(input.dataset.min) || value > Number(input.dataset.max))
            ? "Değer izin verilen aralığın dışında." : "");
    });
});

const booking = document.querySelector("[data-booking]");
if (booking) {
    const service = booking.querySelector("#ServiceId");
    const date = booking.querySelector("#day");
    const pet = booking.querySelector("#PetId");
    const slot = booking.querySelector("#slot");
    const info = booking.querySelector("#slot-info");
    const vet = booking.querySelector("#VeterinarianId");
    const starts = booking.querySelector("#StartsAt");
    const submit = booking.querySelector("#book-submit");
    let request;
    const update = () => {
        const selected = slot.selectedOptions[0];
        vet.value = selected?.dataset.vet || "";
        starts.value = selected?.dataset.starts || "";
        submit.disabled = !starts.value || !pet.value;
    };
    const refresh = async (initial = false) => {
        const oldVet = initial ? vet.value : "";
        const oldStart = initial ? starts.value : "";
        request?.abort();
        request = new AbortController();
        const current = request;
        slot.replaceChildren(new Option("Hekim ve saat seçin", ""));
        update();
        info.textContent = "";
        if (!service.value || !date.value) return;
        const query = new URLSearchParams({ hizmetId: service.value, tarih: date.value });
        if (booking.dataset.id) query.set("randevuId", booking.dataset.id);
        info.textContent = "Uygun saatler yükleniyor…";
        try {
            const response = await fetch("/api/uygun-saatler?" + query, { signal: current.signal });
            const data = await response.json();
            if (!response.ok) throw new Error(data.detail || "Uygun saatler alınamadı.");
            if (current !== request) return;
            for (const item of data) {
                const option = new Option(item.startsAt.slice(11, 16) + " · " + item.veterinarian,
                    item.veterinarianId + "|" + item.startsAt);
                option.dataset.vet = item.veterinarianId;
                option.dataset.starts = item.startsAt;
                option.selected = String(item.veterinarianId) === oldVet && item.startsAt === oldStart;
                slot.add(option);
            }
            info.textContent = data.length ? "" : "Bu tarihte boş saat yok. Başka bir gün seçin.";
            update();
        } catch (error) {
            if (current === request && error.name !== "AbortError") info.textContent = error.message;
        }
    };
    service.addEventListener("change", () => refresh());
    date.addEventListener("change", () => refresh());
    slot.addEventListener("change", update);
    pet.addEventListener("change", update);
    refresh(true);
}

if (window.jQuery && document.querySelector("#report-rows")) {
    const money = new Intl.NumberFormat("tr-TR", { style: "currency", currency: "TRY" });
    jQuery.getJSON("/api/raporlar/hizmetler").done(rows => {
        jQuery("#report-info").text(rows.length ? "" : "Henüz tamamlanan randevu yok.");
        for (const row of rows) {
            const tr = jQuery("<tr>");
            for (const value of [row.name, row.count, money.format(row.revenue)]) tr.append(jQuery("<td>").text(value));
            jQuery("#report-rows").append(tr);
        }
    }).fail(() => jQuery("#report-info").text("Rapor yüklenemedi."));
}
