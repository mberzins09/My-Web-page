// Secret Santa page helpers.
window.secretSanta = {
    // Inserts text at the cursor of an <input>/<textarea> and notifies Blazor's
    // @bind (oninput) so the C# field updates too.
    insertAtCursor: function (el, text) {
        if (!el) return;
        const start = el.selectionStart ?? el.value.length;
        const end = el.selectionEnd ?? el.value.length;
        el.value = el.value.slice(0, start) + text + el.value.slice(end);
        el.focus();
        el.setSelectionRange(start + text.length, start + text.length);
        el.dispatchEvent(new Event('input', { bubbles: true }));
    },

    scrollToBottom: function (el) {
        if (el) el.scrollTop = el.scrollHeight;
    }
};
