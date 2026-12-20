// Конфигурация Tailwind CSS (загружается после CDN-скрипта в _Layout.cshtml)
tailwind.config = {
    theme: {
        extend: {
            fontFamily: {
                sans: ['Inter', 'sans-serif'],
                mono: ['JetBrains Mono', 'monospace'],
            },
            colors: {
                zinc: { 850: '#1f1f22', 900: '#18181b', 950: '#09090b' }
            },
            animation: {
                'pulse-slow': 'pulse 3s cubic-bezier(0.4, 0, 0.6, 1) infinite',
            }
        }
    }
};