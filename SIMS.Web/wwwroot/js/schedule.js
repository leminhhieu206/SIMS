(() => {
    'use strict';
    const rows = document.getElementById('meeting-rows');
    const add = document.getElementById('add-meeting');
    const template = document.getElementById('meeting-template');
    if (!rows || !add || !template) return;
    function update() {
        const meetings = [...rows.querySelectorAll('.meeting-row')];
        meetings.forEach((row, index) => row.querySelectorAll('[data-field]').forEach(field => {
            field.name = 'Meetings[' + index + '].' + field.dataset.field;
            field.id = 'meeting-' + index + '-' + field.dataset.field;
            const label = field.parentElement.querySelector('label');
            if (label) label.htmlFor = field.id;
        }));
        add.disabled = meetings.length >= 20;
        document.getElementById('meeting-empty').hidden = meetings.length > 0;
        document.getElementById('meeting-count').textContent = meetings.length + ' / 20 buổi mỗi tuần';
    }
    add.addEventListener('click', () => {
        if (rows.children.length >= 20) return;
        rows.append(template.content.cloneNode(true));
        update();
        rows.lastElementChild.querySelector('select').focus();
    });
    rows.addEventListener('click', event => {
        const button = event.target.closest('[data-remove-meeting]');
        if (!button) return;
        button.closest('.meeting-row').remove();
        update();
        add.focus();
    });
    document.getElementById('schedule-form').addEventListener('submit', event => {
        if (rows.children.length === 0 && !window.confirm('Lưu lớp không có lịch học? Các buổi học đã xếp sẽ được xóa.')) event.preventDefault();
    });
    update();
})();
