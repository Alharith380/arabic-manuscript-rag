const PAGES = {
  dashboard: "لوحة التحكم",
  ocr: "معالجة المخطوطات",
  docs: "المستندات",
  chat: "المحادثة",
  voice: "الصوت",
  skills: "المهارات",
  settings: "الإعدادات"
};

const pageLoaders = {};

ALown.registerPage = function (page, loader) {
  pageLoaders[page] = loader;
};

ALown.goToPage = function (page) {
  if (!PAGES[page]) return;
  ALown.qsa(".nav-item").forEach(function (item) {
    item.classList.toggle("active", item.dataset.page === page);
  });
  ALown.qsa(".page").forEach(function (sec) {
    sec.classList.toggle("active", sec.id === "page-" + page);
  });
  ALown.qs("#pageTitle").textContent = PAGES[page];
  if (pageLoaders[page]) pageLoaders[page]();
  if (window.innerWidth <= 900) {
    ALown.qs("#sidebar").classList.add("collapsed");
  }
};

function initNav() {
  ALown.qsa(".nav-item").forEach(function (item) {
    item.addEventListener("click", function () {
      ALown.goToPage(item.dataset.page);
    });
  });
  ALown.qsa(".nav-group-toggle").forEach(function (toggle) {
    toggle.addEventListener("click", function () {
      toggle.parentElement.classList.toggle("open");
    });
  });
  ALown.qsa("[data-goto]").forEach(function (btn) {
    btn.addEventListener("click", function () {
      ALown.goToPage(btn.dataset.goto);
    });
  });
  ALown.qs("#sidebarToggle").addEventListener("click", function () {
    ALown.qs("#sidebar").classList.toggle("collapsed");
  });
  ALown.qs("#keyPill").addEventListener("click", function () {
    ALown.goToPage("settings");
  });
}

initNav();

ALown.checkApiKey = async function () {
  try {
    const res = await ALown.api("/api/settings/api-key");
    const pill = ALown.qs("#keyPillText");
    const badge = ALown.qs("#keyPillState");
    if (res && res.configured) {
      pill.textContent = "مفعل";
      badge.textContent = "نشط";
      badge.className = "label label-ok";
    } else {
      pill.textContent = "غير مفعل";
      badge.textContent = "ضعيف";
      badge.className = "label label-warn";
    }
  } catch (e) {
    const pill = ALown.qs("#keyPillText");
    pill.textContent = "غير متاح";
  }
};