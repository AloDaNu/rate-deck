window.portalUi = {
    showToast(message, type = 'info') {
        const container = document.getElementById('toastContainer');
        if (!container) return;

        const tags = { success: '[OK]', error: '[ERR]', warning: '[WARN]', info: '[INFO]' };
        const borders = {
            success: 'border-teal-400',
            error: 'border-red-500',
            warning: 'border-amber-400',
            info: 'border-amber-400'
        };
        const tagColors = {
            success: 'text-teal-400',
            error: 'text-red-400',
            warning: 'text-amber-400',
            info: 'text-amber-400'
        };

        const el = document.createElement('div');
        el.className = `toast-item px-4 py-3 bg-[#181a20] border-2 ${borders[type] || borders.info} text-[#eef0f4] shadow-[4px_4px_0px_#07080a] flex items-center gap-3 text-xs sm:text-sm max-w-sm font-mono-retro`;
        el.innerHTML = `<span class="font-bold ${tagColors[type] || tagColors.info}">${tags[type] || '[INFO]'}</span><span class="font-sans">${message}</span>`;
        container.appendChild(el);

        setTimeout(() => {
            el.style.opacity = '0';
            el.style.transform = 'translateY(8px)';
            el.style.transition = 'all 0.2s ease';
            setTimeout(() => el.remove(), 220);
        }, 3800);
    },

    triggerConfetti() {
        const canvas = document.getElementById('confettiCanvas');
        if (!canvas) return;
        const ctx = canvas.getContext('2d');
        canvas.width = window.innerWidth;
        canvas.height = window.innerHeight;

        const colors = ['#e8a838', '#2dd4bf', '#e5484d', '#60a5fa', '#eef0f4'];
        const particles = Array.from({ length: 70 }, () => ({
            x: canvas.width / 2,
            y: canvas.height * 0.4,
            vx: (Math.random() - 0.5) * 14,
            vy: (Math.random() - 0.9) * 14,
            size: 6 + Math.random() * 5,
            color: colors[Math.floor(Math.random() * colors.length)],
            alpha: 1,
            decay: 0.015 + Math.random() * 0.015
        }));

        const tick = () => {
            ctx.clearRect(0, 0, canvas.width, canvas.height);
            let alive = false;
            for (const p of particles) {
                p.x += p.vx;
                p.y += p.vy;
                p.vy += 0.35;
                p.alpha -= p.decay;
                if (p.alpha > 0) {
                    alive = true;
                    ctx.save();
                    ctx.globalAlpha = p.alpha;
                    ctx.fillStyle = p.color;
                    ctx.fillRect(p.x, p.y, p.size, p.size);
                    ctx.restore();
                }
            }
            if (alive) requestAnimationFrame(tick);
            else ctx.clearRect(0, 0, canvas.width, canvas.height);
        };
        requestAnimationFrame(tick);
    },

    copyText(text, label = 'Скопировано') {
        navigator.clipboard?.writeText(text).then(() => {
            this.showToast(`${label}: ${text}`, 'success');
        });
    }
};
