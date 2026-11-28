/**
 * MindMapVisualizer.js
 * Interactive Mental Health Mind Map Graph
 * Visualizes:
 *   Left Side: Self-Identifying Mental Health Status (Indicators & Severity)
 *   Center: Overall Mental Health Profile
 *   Right Side: Guidance for Support (Coping Strategies & Helplines)
 */

class MindMapVisualizer {
    constructor(container, options = {}) {
        this.container = typeof container === 'string' ? document.getElementById(container) : container;
        if (!this.container) throw new Error("MindMapVisualizer: Container element not found");

        this.options = Object.assign({
            nodeWidth: 255,
            nodeHeight: 80,
            horizontalGap: 135,
            verticalGap: 22,
            interactive: true
        }, options);

        this.data = null;
        this.scale = 1;
        this.panX = 0;
        this.panY = 0;
        this.fitScale = 1;
        this.fitPanX = 0;
        this.fitPanY = 0;
        this.isDragging = false;
        this.hasDragged = false;
        this.startX = 0;
        this.startY = 0;

        this.initDOM();
        this.bindEvents();
    }

    initDOM() {
        this.container.classList.add('mindmap-viewport');
        this.container.innerHTML = `
            <div class="mindmap-toolbar">
                <button class="mindmap-btn" data-action="zoom-in" title="Zoom In">➕</button>
                <button class="mindmap-btn" data-action="zoom-out" title="Zoom Out">➖</button>
                <button class="mindmap-btn" data-action="reset" title="Reset View">⟲</button>
            </div>
            <div class="mindmap-canvas-wrap">
                <svg class="mindmap-svg-lines"></svg>
                <div class="mindmap-nodes-layer"></div>
            </div>
            <div class="mindmap-node-modal hidden">
                <div class="mindmap-modal-card">
                    <button class="mindmap-modal-close">&times;</button>
                    <div class="mindmap-modal-header">
                        <span class="mindmap-modal-icon"></span>
                        <div style="flex:1; min-width:0;">
                            <h3 class="mindmap-modal-title"></h3>
                            <span class="mindmap-modal-badge"></span>
                        </div>
                        <button type="button" class="tts-btn mindmap-modal-tts" style="margin-right:28px;">🔊 Listen</button>
                    </div>
                    <p class="mindmap-modal-subtitle"></p>
                    <div class="mindmap-modal-desc"></div>
                </div>
            </div>
        `;

        this.canvasWrap = this.container.querySelector('.mindmap-canvas-wrap');
        this.svg = this.container.querySelector('.mindmap-svg-lines');
        this.nodesLayer = this.container.querySelector('.mindmap-nodes-layer');
        this.modal = this.container.querySelector('.mindmap-node-modal');
    }

    bindEvents() {
        // Pan & Drag
        this.container.addEventListener('mousedown', (e) => {
            if (e.target.closest('.mindmap-btn') || e.target.closest('.mindmap-node-modal')) return;
            this.isDragging = true;
            this.hasDragged = false;
            this.startX = e.clientX - this.panX;
            this.startY = e.clientY - this.panY;
            this.container.style.cursor = 'grabbing';
        });

        window.addEventListener('mousemove', (e) => {
            if (!this.isDragging) return;
            const nextX = e.clientX - this.startX;
            const nextY = e.clientY - this.startY;
            if (Math.abs(nextX - this.panX) > 3 || Math.abs(nextY - this.panY) > 3) {
                this.hasDragged = true;
            }
            this.panX = nextX;
            this.panY = nextY;
            this.updateTransform();
        });

        window.addEventListener('mouseup', () => {
            if (this.isDragging) {
                this.isDragging = false;
                this.container.style.cursor = 'grab';
                setTimeout(() => { this.hasDragged = false; }, 0);
            }
        });

        // Zoom via wheel (ignore wheel inside open modal so long text scrolls normally)
        this.container.addEventListener('wheel', (e) => {
            if (e.target.closest('.mindmap-node-modal')) return;
            e.preventDefault();
            const delta = e.deltaY < 0 ? 0.1 : -0.1;
            this.scale = Math.min(Math.max(0.4, this.scale + delta), 1.8);
            this.updateTransform();
        }, { passive: false });

        // Toolbar buttons
        this.container.querySelector('.mindmap-toolbar').addEventListener('click', (e) => {
            const btn = e.target.closest('.mindmap-btn');
            if (!btn) return;
            const action = btn.dataset.action;
            if (action === 'zoom-in') {
                this.scale = Math.min(1.8, this.scale + 0.15);
            } else if (action === 'zoom-out') {
                this.scale = Math.max(0.4, this.scale - 0.15);
            } else if (action === 'reset') {
                this.resetView();
            }
            this.updateTransform();
        });

        // Modal close (button, backdrop, or Escape key)
        const closeModal = () => {
            this.modal.classList.add('hidden');
            window.MindMapTTS?.stop();
        };
        this.modal.querySelector('.mindmap-modal-close').addEventListener('click', closeModal);
        this.modal.addEventListener('click', (e) => {
            if (e.target === this.modal) closeModal();
        });
        window.addEventListener('keydown', (e) => {
            if (e.key === 'Escape' && !this.modal.classList.contains('hidden')) {
                closeModal();
            }
        });
        this.modal.querySelector('.mindmap-modal-tts').addEventListener('click', (e) => {
            const title = this.modal.querySelector('.mindmap-modal-title').textContent || '';
            const sub = this.modal.querySelector('.mindmap-modal-subtitle').textContent || '';
            const desc = this.modal.querySelector('.mindmap-modal-desc').textContent || '';
            window.MindMapTTS?.speak(`${title}. ${sub}. ${desc}`, e.currentTarget);
        });
    }

    resetView() {
        this.scale = this.fitScale || 1;
        this.panX = this.fitPanX || 0;
        this.panY = this.fitPanY || 0;
        this.updateTransform();
    }

    updateTransform() {
        this.canvasWrap.style.transform = `translate(${this.panX}px, ${this.panY}px) scale(${this.scale})`;
    }

    getNodeProps(node) {
        if (!node) return { id: '', type: '', title: '', subtitle: '', description: '', icon: '🧠', color: '#4f8f9d', badge: null, children: [] };
        return {
            id: node.id || node.Id || '',
            type: node.type || node.Type || '',
            title: node.title || node.Title || '',
            subtitle: node.subtitle || node.Subtitle || '',
            description: node.description || node.Description || '',
            icon: node.icon || node.Icon || '🧠',
            color: node.color || node.Color || '#4f8f9d',
            badge: node.badge || node.Badge || null,
            children: node.children || node.Children || []
        };
    }

    render(treeData) {
        this.data = treeData;
        this.nodesLayer.innerHTML = '';
        this.svg.innerHTML = '';

        if (!treeData) return;

        const rootProps = this.getNodeProps(treeData);

        const nw = this.options.nodeWidth;
        const nh = this.options.nodeHeight;

        // Separate branches: Left vs Right
        // Left: indicators/domains (Self-identification)
        // Right: guidance/interventions/support (Guidance & Support)
        const leftBranches = [];
        const rightBranches = [];

        if (rootProps.children && rootProps.children.length > 0) {
            rootProps.children.forEach(child => {
                const cProps = this.getNodeProps(child);
                const id = cProps.id.toLowerCase();
                const type = cProps.type.toLowerCase();
                if (id.includes('indicator') || id.includes('domain') || type === 'status') {
                    leftBranches.push(child);
                } else {
                    rightBranches.push(child);
                }
            });
            // If all fell into one side, balance them
            if (leftBranches.length === 0 && rightBranches.length > 1) {
                leftBranches.push(rightBranches.shift());
            }
        }

        const leftNodesFlat = [];
        leftBranches.forEach(branch => {
            const bProps = this.getNodeProps(branch);
            if (bProps.children && bProps.children.length > 0) {
                bProps.children.forEach(c => leftNodesFlat.push(c));
            } else {
                leftNodesFlat.push(branch);
            }
        });

        const rightNodesFlat = [];
        rightBranches.forEach(branch => {
            const bProps = this.getNodeProps(branch);
            if (bProps.children && bProps.children.length > 0) {
                bProps.children.forEach(c => rightNodesFlat.push(c));
            } else {
                rightNodesFlat.push(branch);
            }
        });

        const leftTotalH = leftNodesFlat.length > 0
            ? leftNodesFlat.length * nh + (leftNodesFlat.length - 1) * this.options.verticalGap
            : nh;
        const rightTotalH = rightNodesFlat.length > 0
            ? rightNodesFlat.length * nh + (rightNodesFlat.length - 1) * this.options.verticalGap
            : nh;

        // Container & virtual canvas dimensions (expand with generous padding so nodes & toolbar never overlap)
        const rect = this.container.getBoundingClientRect();
        const viewW = Math.max(rect.width, 600);
        const viewH = Math.max(rect.height, 520);
        const minGraphW = nw * 3.18 + this.options.horizontalGap * 2 + 180;
        const minGraphH = Math.max(leftTotalH, rightTotalH, nh * 1.2) + 160;
        const width = Math.max(viewW, minGraphW);
        const height = Math.max(viewH, minGraphH);

        const cx = width / 2;
        const cy = height / 2;

        // 1. Position Root Node
        const rootPos = { x: cx - (nw * 1.15) / 2, y: cy - (nh * 1.2) / 2, w: nw * 1.15, h: nh * 1.2 };
        this.createNodeEl(treeData, rootPos.x, rootPos.y, rootPos.w, rootPos.h, 'node-root');

        const lines = [];

        // 2. Layout Left Branches (Self-Identification)
        let leftStartY = cy - leftTotalH / 2;
        const leftX = rootPos.x - this.options.horizontalGap - nw;

        leftNodesFlat.forEach(node => {
            const nProps = this.getNodeProps(node);
            const ny = leftStartY;
            leftStartY += nh + this.options.verticalGap;
            this.createNodeEl(node, leftX, ny, nw, nh, 'node-left');

            // Line from root left to node right
            lines.push({
                x1: rootPos.x,
                y1: rootPos.y + rootPos.h / 2,
                x2: leftX + nw,
                y2: ny + nh / 2,
                color: nProps.color || '#3a7482'
            });
        });

        // 3. Layout Right Branches (Guidance & Support)
        let rightStartY = cy - rightTotalH / 2;
        const rightX = rootPos.x + rootPos.w + this.options.horizontalGap;

        rightNodesFlat.forEach(node => {
            const nProps = this.getNodeProps(node);
            const ny = rightStartY;
            rightStartY += nh + this.options.verticalGap;
            this.createNodeEl(node, rightX, ny, nw, nh, 'node-right');

            // Line from root right to node left
            lines.push({
                x1: rootPos.x + rootPos.w,
                y1: rootPos.y + rootPos.h / 2,
                x2: rightX,
                y2: ny + nh / 2,
                color: nProps.color || '#5ca074'
            });
        });

        // 4. Render SVG Connector Curves
        this.renderLines(lines, width, height);

        // Adjust canvas wrapper size and fit cleanly inside viewport
        this.canvasWrap.style.width = width + 'px';
        this.canvasWrap.style.height = height + 'px';
        this.svg.setAttribute('width', width);
        this.svg.setAttribute('height', height);

        const fitScale = Math.min(1, Math.max(0.42, Math.min((viewW - 56) / width, (viewH - 88) / height)));
        this.fitScale = fitScale;
        this.fitPanX = (viewW - width) / 2;
        this.fitPanY = (viewH - height) / 2 + 16;

        this.resetView();
    }

    createNodeEl(node, x, y, w, h, extraClass = '') {
        const props = this.getNodeProps(node);
        const div = document.createElement('div');
        div.className = `mindmap-node ${extraClass} ${props.type || ''}`;
        div.style.left = `${x}px`;
        div.style.top = `${y}px`;
        div.style.width = `${w}px`;
        div.style.height = `${h}px`;
        if (props.color) {
            div.style.setProperty('--accent-color', props.color);
        }

        const icon = this.escape(props.icon || '🧠');
        const badge = props.badge ? `<span class="node-badge" style="background:${this.escape(props.color || '#4f8f9d')}">${this.escape(props.badge)}</span>` : '';
        const subtitle = props.subtitle ? `<div class="node-sub">${this.escape(props.subtitle)}</div>` : '';

        div.innerHTML = `
            <div class="node-body">
                <span class="node-icon">${icon}</span>
                <div class="node-text">
                    <div class="node-title">${this.escape(props.title)}</div>
                    ${subtitle}
                </div>
            </div>
            ${badge}
        `;

        div.addEventListener('click', (e) => {
            e.stopPropagation();
            if (this.hasDragged) return;
            this.showNodeDetails(node);
        });

        this.nodesLayer.appendChild(div);
    }

    renderLines(lines, w, h) {
        let svgHtml = '';
        lines.forEach(l => {
            const dx = Math.abs(l.x2 - l.x1) * 0.55;
            // Cubic bezier curve
            const d = `M ${l.x1} ${l.y1} C ${l.x1 < l.x2 ? l.x1 + dx : l.x1 - dx} ${l.y1}, ${l.x1 < l.x2 ? l.x2 - dx : l.x2 + dx} ${l.y2}, ${l.x2} ${l.y2}`;
            svgHtml += `
                <path d="${d}"
                      fill="none"
                      stroke="${l.color}"
                      stroke-width="2.5"
                      stroke-opacity="0.6"
                      stroke-linecap="round" />
            `;
        });
        this.svg.innerHTML = svgHtml;
    }

    showNodeDetails(node) {
        const props = this.getNodeProps(node);
        this.modal.querySelector('.mindmap-modal-icon').textContent = props.icon || '🧠';
        this.modal.querySelector('.mindmap-modal-title').textContent = props.title || '';
        const badgeEl = this.modal.querySelector('.mindmap-modal-badge');
        if (props.badge) {
            badgeEl.textContent = props.badge;
            badgeEl.style.background = props.color || '#4f8f9d';
            badgeEl.classList.remove('hidden');
        } else {
            badgeEl.classList.add('hidden');
        }
        this.modal.querySelector('.mindmap-modal-subtitle').textContent = props.subtitle || '';
        const rawDesc = props.description || 'No additional details provided.';
        const formattedDesc = this.escape(rawDesc)
            .replace(/\*\*(.+?)\*\*/g, '<strong>$1</strong>')
            .replace(/\*(.+?)\*/g, '<em>$1</em>')
            .split('\n')
            .filter(p => p.trim() !== '')
            .map(p => `<p>${p}</p>`)
            .join('');
        const descEl = this.modal.querySelector('.mindmap-modal-desc');
        descEl.innerHTML = formattedDesc;
        descEl.scrollTop = 0;
        this.modal.classList.remove('hidden');
    }

    escape(text) {
        if (!text) return '';
        const div = document.createElement('div');
        div.textContent = text;
        return div.innerHTML;
    }
}
