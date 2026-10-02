ALown.toast = function (message, isError) {
  const box = {
    success: function () {
      const el = document.createElement("div");
      el.className = "toast success";
      el.textContent = message;
      ALown.qs("#toastContainer").appendChild(el);
      setTimeout(function () {
        el.remove();
      }, 3500);
    },
    error: function () {
      const el = document.createElement("div");
      el.className = "toast error";
      el.textContent = message;
      ALown.qs("#toastContainer").appendChild(el);
      setTimeout(function () {
        el.remove();
      }, 4500);
    }
  };
  (isError ? box.error : box.success)();
};