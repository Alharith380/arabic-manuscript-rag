let allDocs = [];

function stateLabel(status) {
  const map = {
    Completed: { text: "مكتملة", cls: "label-ok" },
    Failed: { text: "فاشلة", cls: "label-err" },
    Pending: { text: "قيد الانتظار", cls: "label-warn" }
  };
  return map[status] || { text: status || "مجهول", cls: "label-warn" };
}

function renderDocs(list) {
  const body = ALown.qs("#docsBody");
  const empty = ALown.qs("#docsEmpty");
  const table = ALown.qs("#docsTable");
  body.innerHTML = "";
  const rows = list.map(function (doc) {
    const st = stateLabel(doc.status);
    return (
      '<tr>' +
      '<td>' + ALown.escapeHtml(doc.name) + '</td>' +
      '<td><span class="label ' + st.cls + '">' + st.text + '</span></td>' +
      '<td>' + (doc.chunkCount ?? 0) + '</td>' +
      '<td>' + ALown.timeAr(doc.createdAt) + '</td>' +
      '<td>' +
      '<div class="table-actions">' +
      '<button class="btn btn-sm btn-ghost" data-view="' + doc.id + '">عرض</button>' +
      '<button class="btn btn-sm btn-danger" data-delete="' + doc.id + '">حذف</button>' +
      '</div>' +
      '</td>' +
      '</tr>'
    );
  }).join("");
  table.classList.toggle("hidden", list.length === 0);
  empty.classList.toggle("hidden", list.length > 0);
  body.innerHTML = rows;
}

function openDocDetail(id) {
  try {
    const doc = allDocs.find(function (d) {
      return String(d.id) === String(id);
    });
    if (!doc) {
      ALown.toast("المستند غير موجود", true);
      return;
    }
    ALown.qs("#docDetailName").textContent = doc.name;
    const st = stateLabel(doc.status);
    const stEl = ALown.qs("#docDetailStatus");
    stEl.className = "label " + st.cls;
    stEl.textContent = st.text;
    ALown.qs("#docDetailChunks").textContent = "المقاطع: " + (doc.chunkCount ?? 0);
    ALown.qs("#docDetailText").textContent = doc.extractedText || "لا يوجد نص مستخرج.";
    ALown.qs("#docModal").classList.remove("hidden");
  } catch (e) {
    ALown.toast(e.message, true);
  }
}

async function deleteDoc(id) {
  if (!confirm("هل تريد حذف هذا المستند نهائياً؟")) return;
  try {
    await ALown.api("/api/documents/" + id, { method: "DELETE" });
    ALown.toast("تم حذف المستند");
    loadDocs();
    loadStats();
  } catch (e) {
    ALown.toast(e.message, true);
  }
}

async function loadDocs() {
  try {
    const docs = await ALown.api("/api/documents");
    allDocs = Array.isArray(docs) ? docs : [];
    renderDocs(allDocs);
  } catch (e) {
    ALown.toast(e.message, true);
  }
}

function bindDocActions() {
  ALown.qs("#docsBody").addEventListener("click", function (e) {
    const view = e.target.closest("[data-view]");
    if (view) {
      openDocDetail(view.dataset.view);
      return;
    }
    const del = e.target.closest("[data-delete]");
    if (del) deleteDoc(del.dataset.delete);
  });
  ALown.qs("#docModalClose").addEventListener("click", function () {
    ALown.qs("#docModal").classList.add("hidden");
  });
  ALown.qs("#docModal").addEventListener("click", function (e) {
    if (e.target === ALown.qs("#docModal")) {
      ALown.qs("#docModal").classList.add("hidden");
    }
  });
  ALown.qs("#docSearch").addEventListener("input", function () {
    const q = (ALown.qs("#docSearch").value || "").trim().toLowerCase();
    const filtered = q
      ? allDocs.filter(function (d) {
          return (d.name || "").toLowerCase().includes(q);
        })
      : allDocs;
    renderDocs(filtered);
  });
}

bindDocActions();

ALown.registerPage("docs", loadDocs);