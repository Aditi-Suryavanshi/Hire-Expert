document.addEventListener('DOMContentLoaded', () => {
    // 1. Logo Cutout Reveal (runs once per browser session for crispness + speed)
    const overlay = document.getElementById('heRevealOverlay');
    if (overlay) {
        const reduced = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
        const alreadySeen = sessionStorage.getItem('he_intro_seen') === '1';
        if (reduced || alreadySeen) {
            overlay.remove();
        } else {
            sessionStorage.setItem('he_intro_seen', '1');
            setTimeout(() => {
                overlay.classList.add('hidden');
                setTimeout(() => overlay.remove(), 600);
            }, 1750);
        }
    }

    // 2. Sticky Navbar Shadow
    const navbar = document.querySelector('.he-navbar');
    if (navbar) {
        const onScroll = () => navbar.classList.toggle('scrolled', window.scrollY > 18);
        window.addEventListener('scroll', onScroll, { passive: true });
        onScroll();
    }

    // 3. Scroll-Triggered Reveal Animations
    const revealItems = document.querySelectorAll('.reveal-on-scroll');
    if (revealItems.length > 0 && 'IntersectionObserver' in window) {
        const observer = new IntersectionObserver((entries, obs) => {
            entries.forEach(entry => {
                if (entry.isIntersecting) {
                    entry.target.classList.add('is-visible');
                    obs.unobserve(entry.target);
                }
            });
        }, { threshold: 0.12 });
        revealItems.forEach(item => observer.observe(item));
    } else {
        revealItems.forEach(item => item.classList.add('is-visible'));
    }

    // 4. Dashboard Sidebar Toggle (Mobile)
    const sidebar = document.getElementById('dashboardSidebar');
    const backdrop = document.getElementById('sidebarBackdrop');
    const toggleBtn = document.getElementById('sidebarToggleBtn');
    const closeBtn = document.getElementById('sidebarCloseBtn');

    function closeSidebar() {
        sidebar?.classList.remove('open');
        backdrop?.classList.remove('show');
    }

    toggleBtn?.addEventListener('click', () => {
        sidebar?.classList.toggle('open');
        backdrop?.classList.toggle('show');
    });
    closeBtn?.addEventListener('click', closeSidebar);
    backdrop?.addEventListener('click', closeSidebar);

    // 5. Show / Hide Password toggles
    document.querySelectorAll('[data-toggle-password]').forEach(btn => {
        btn.addEventListener('click', () => {
            const targetId = btn.getAttribute('data-toggle-password');
            const input = document.getElementById(targetId);
            if (!input) return;
            const isPwd = input.type === 'password';
            input.type = isPwd ? 'text' : 'password';
            const icon = btn.querySelector('i');
            if (icon) {
                icon.className = isPwd ? 'bi bi-eye-slash' : 'bi bi-eye';
            }
        });
    });

    // 6. Auto-dismiss flash alerts softly
    document.querySelectorAll('.he-alert[data-auto-dismiss]').forEach(el => {
        setTimeout(() => {
            el.style.transition = 'opacity 0.4s ease, transform 0.4s ease';
            el.style.opacity = '0';
            el.style.transform = 'translateY(-8px)';
            setTimeout(() => el.remove(), 420);
        }, 5500);
    });

    // 7. Submit button spinner feedback (prevents accidental double posts)
    document.querySelectorAll('form[data-loading-btn]').forEach(form => {
        form.addEventListener('submit', () => {
            if (typeof form.checkValidity === 'function' && !form.checkValidity()) return;
            const btn = form.querySelector('button[type="submit"]:not([formnovalidate])');
            if (btn && !btn.classList.contains('btn-loading')) {
                btn.classList.add('btn-loading');
                const original = btn.innerHTML;
                btn.setAttribute('data-original-html', original);
                btn.innerHTML = `<span class="spinner-border spinner-border-sm me-2" role="status"></span>Processing...`;
                setTimeout(() => {
                    if (btn.classList.contains('btn-loading')) {
                        btn.classList.remove('btn-loading');
                        btn.innerHTML = original;
                    }
                }, 8000);
            }
        });
    });

    // 8. Authenticated Live Notification Count + SignalR Real-time Hub
    const badge = document.getElementById('notifCountBadge');
    if (badge) {
        fetch('/api/notifications/unread-count', { credentials: 'same-origin' })
            .then(r => r.ok ? r.json() : null)
            .then(data => {
                if (!data) return;
                badge.textContent = data.count > 99 ? '99+' : data.count;
                badge.style.display = data.count > 0 ? 'inline-flex' : 'none';
            })
            .catch(() => { });

        if (window.signalR) {
            const connection = new signalR.HubConnectionBuilder()
                .withUrl('/hubs/notifications')
                .withAutomaticReconnect()
                .build();

            connection.on('ReceiveNotification', payload => {
                if (payload && typeof payload.unreadCount === 'number') {
                    badge.textContent = payload.unreadCount > 99 ? '99+' : payload.unreadCount;
                    badge.style.display = payload.unreadCount > 0 ? 'inline-flex' : 'none';
                }
                showToast(payload?.title || 'New Notification', payload?.message || '', payload?.linkUrl);
            });

            connection.start().catch(() => { });
        }
    }

    function showToast(title, message, linkUrl) {
        let container = document.getElementById('heToastContainer');
        if (!container) {
            container = document.createElement('div');
            container.id = 'heToastContainer';
            container.style.cssText = 'position:fixed;bottom:20px;right:20px;z-index:1090;display:flex;flex-direction:column;gap:10px;max-width:340px;';
            document.body.appendChild(container);
        }
        const toast = document.createElement('div');
        toast.className = 'he-card p-3';
        toast.style.cssText = 'border-left:4px solid #A99BEA;box-shadow:0 12px 32px rgba(37,48,71,0.14);animation:heFadeUp 0.3s ease;';
        toast.innerHTML = `
            <div class="d-flex justify-content-between align-items-start gap-2">
                <div>
                    <div class="fw-bold small" style="color:#253047;">${escapeHtml(title)}</div>
                    <div class="small text-muted-soft mt-1">${escapeHtml(message)}</div>
                    ${linkUrl ? `<a href="${escapeHtml(linkUrl)}" class="small fw-semibold d-inline-block mt-1">View &rarr;</a>` : ''}
                </div>
                <button type="button" class="btn-close btn-sm" aria-label="Close"></button>
            </div>`;
        toast.querySelector('.btn-close')?.addEventListener('click', () => toast.remove());
        container.appendChild(toast);
        setTimeout(() => toast.remove(), 6500);
    }

    function escapeHtml(str) {
        const div = document.createElement('div');
        div.textContent = str || '';
        return div.innerHTML;
    }
});
