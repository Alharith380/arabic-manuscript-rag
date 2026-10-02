ALown.apiKey = "";

ALown.setApiKey = function (key) {
  ALown.apiKey = key || "";
  localStorage.setItem("alown.apiKey", ALown.apiKey);
};

ALown.loadApiKey = function () {
  const stored = localStorage.getItem("alown.apiKey");
  if (stored) ALown.setApiKey(stored);
  return !!stored;
};

ALown.api = async function (url, options) {
  options = options || {};
  const headers = Object.assign({}, options.headers || {});
  if (ALown.apiKey) headers["X-API-Key"] = ALown.apiKey;
  if (options.body && typeof options.body !== "string" && !(options.body instanceof FormData)) {
    headers["Content-Type"] = "application/json";
    options.body = JSON.stringify(options.body);
  }
  const res = await fetch(url, Object.assign({}, options, { headers }));
  const isJson = (res.headers.get("content-type") || "").includes("application/json");
  const body = isJson ? await res.json() : await res.text();
  if (!res.ok) {
    let message = "حدث خطأ أثناء الطلب";
    if (isJson && body && body.error) message = body.error;
    else if (isJson && body && body.detail) message = typeof body.detail === "string" ? body.detail : message;
    else if (!isJson && body) message = body;
    if (res.status === 401) {
      ALown.toast("مفتاح API غير صالح", true);
      return { error: message, status: res.status };
    }
    if (res.status === 400 && message.indexOf("API Key") !== -1) {
      ALown.toast("المفتاح غير محدد. أدخله من الإعدادات أولاً", true);
      ALown.goToPage("settings");
      return { error: message, status: res.status };
    }
    const err = new Error(message);
    err.status = res.status;
    throw err;
  }
  if (res.status === 204) return null;
  return body;
};