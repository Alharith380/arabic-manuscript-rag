window.ALown = window.ALown || {};

ALown.qs = function (sel) {
  return document.querySelector(sel);
};

ALown.qsa = function (sel) {
  return document.querySelectorAll(sel);
};

ALown.escapeHtml = function (text) {
  if (text === null || text === undefined) {
    return "";
  }
  return String(text).replace(/[&<>"']/g, function (c) {
    return {
      "&": "&amp;",
      "<": "&lt;",
      ">": "&gt;",
      '"': "&quot;",
      "'": "&#39;"
    }[c];
  });
};

ALown.statusAr = function (status) {
  const map = {
    Completed: "مكتملة",
    Failed: "فاشلة",
    Pending: "قيد الانتظار"
  };
  return map[status] || status || "مجهول";
};

ALown.timeAr = function (iso) {
  if (!iso) return "-";
  const d = new Date(iso);
  return d.toLocaleString("ar-EG", {
    year: "numeric",
    month: "short",
    day: "numeric"
  });
};