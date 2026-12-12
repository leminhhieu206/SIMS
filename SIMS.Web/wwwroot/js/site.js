(() => {
    'use strict';
    document.querySelectorAll('.sidebar-link.active').forEach(link => link.setAttribute('aria-current', 'page'));
    const normalize = value => value.toLocaleLowerCase('vi').normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/đ/g, 'd');
    document.querySelectorAll('[data-student-directory]').forEach(directory => {
        const rows = [...directory.querySelectorAll('[data-directory-row]')];
        const search = directory.querySelector('[data-directory-search]');
        const department = directory.querySelector('[data-directory-department]');
        const summary = directory.querySelector('[data-directory-summary]');
        const previous = directory.querySelector('[data-directory-prev]');
        const next = directory.querySelector('[data-directory-next]');
        const empty = directory.querySelector('[data-directory-empty]');
        const pageSize = Number(directory.dataset.pageSize) || 10;
        let page = 0;
        function render() {
            const query = normalize(search.value.trim());
            const matches = rows.filter(row => normalize(row.dataset.search).includes(query) && (!department.value || row.dataset.department === department.value));
            page = Math.min(page, Math.max(0, Math.ceil(matches.length / pageSize) - 1));
            const visible = new Set(matches.slice(page * pageSize, (page + 1) * pageSize));
            rows.forEach(row => { row.hidden = !visible.has(row); });
            empty.hidden = matches.length > 0;
            summary.textContent = matches.length ? `${page * pageSize + 1}–${Math.min((page + 1) * pageSize, matches.length)} / ${matches.length} sinh viên` : '0 sinh viên';
            previous.disabled = page === 0;
            next.disabled = (page + 1) * pageSize >= matches.length;
        }
        search.addEventListener('input', () => { page = 0; render(); });
        department.addEventListener('change', () => { page = 0; render(); });
        previous.addEventListener('click', () => { page--; render(); });
        next.addEventListener('click', () => { page++; render(); });
        render();
    });
})();
