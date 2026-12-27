// What a page finds in its browser: window, document, elements, events, timers, fetch. It stands on the functions of
// ScriptBridge.cs, which this function gets as "$" and which nobody else can reach. Elements are objects of ScriptNode there.
(function ($, window) {
  'use strict';
  const ID = Symbol('id'), LISTENERS = Symbol('listeners'), STATE = Symbol('state');
  const define = (target, values) => {
    for (const name of Object.getOwnPropertyNames(values)) {
      Object.defineProperty(target, name, { ...Object.getOwnPropertyDescriptor(values, name), enumerable: false, configurable: true });
    }
    return target;
  };
  const text = value => value === null || value === undefined ? '' : String(value);
  const run = (action, ...values) => { try { return action(...values); } catch (error) { report(error); } };
  const report = error => {
    $.log('error', error && error.stack ? `${error}\n${error.stack}` : String(error));
    const event = new ErrorEvent('error', { message: String(error && error.message || error), error });
    fire(window, event);
  };

  // Events.
  class Event {
    constructor(type, init = {}) {
      this[STATE] = { target: null, current: null, phase: 0, stop: false, stopNow: false, prevented: false, path: [], trusted: false };
      this.type = String(type);
      this.bubbles = !!(init && init.bubbles);
      this.cancelable = !!(init && init.cancelable);
      this.composed = !!(init && init.composed);
      this.timeStamp = $.now();
    }
    get target() { return this[STATE].target; }
    get srcElement() { return this[STATE].target; }
    get currentTarget() { return this[STATE].current; }
    get eventPhase() { return this[STATE].phase; }
    get defaultPrevented() { return this[STATE].prevented; }
    get isTrusted() { return this[STATE].trusted; }
    get returnValue() { return !this[STATE].prevented; }
    set returnValue(value) { if (!value) this.preventDefault(); }
    get cancelBubble() { return this[STATE].stop; }
    set cancelBubble(value) { if (value) this.stopPropagation(); }
    preventDefault() { if (this.cancelable) this[STATE].prevented = true; }
    stopPropagation() { this[STATE].stop = true; }
    stopImmediatePropagation() { this[STATE].stop = this[STATE].stopNow = true; }
    composedPath() { return this[STATE].path.slice(); }
    initEvent(type, bubbles, cancelable) { this.type = type; this.bubbles = !!bubbles; this.cancelable = !!cancelable; }
  }
  const eventClass = (Base, names) => class extends Base {
    constructor(type, init = {}) {
      super(type, init);
      for (const name in names) this[name] = init && init[name] !== undefined ? init[name] : names[name];
    }
  };
  const named = (name, value) => { Object.defineProperty(value, 'name', { value: name }); return value; };
  const UIEvent = named('UIEvent', eventClass(Event, { detail: 0, view: null }));
  const CustomEvent = named('CustomEvent', class extends Event {
    constructor(type, init = {}) { super(type, init); this.detail = init && init.detail !== undefined ? init.detail : null; }
    initCustomEvent(type, bubbles, cancelable, detail) { this.initEvent(type, bubbles, cancelable); this.detail = detail; }
  });
  const keysHeld = { ctrlKey: false, shiftKey: false, altKey: false, metaKey: false };
  const MouseEvent = named('MouseEvent', eventClass(UIEvent, { ...keysHeld, button: 0, buttons: 0, clientX: 0, clientY: 0, pageX: 0, pageY: 0, screenX: 0, screenY: 0, offsetX: 0, offsetY: 0, relatedTarget: null }));
  const PointerEvent = named('PointerEvent', eventClass(MouseEvent, { pointerId: 1, pointerType: 'mouse', isPrimary: true }));
  const KeyboardEvent = named('KeyboardEvent', eventClass(UIEvent, { ...keysHeld, key: '', code: '', keyCode: 0, which: 0, repeat: false, isComposing: false }));
  const InputEvent = named('InputEvent', eventClass(UIEvent, { data: null, inputType: '' }));
  const FocusEvent = named('FocusEvent', eventClass(UIEvent, { relatedTarget: null }));
  const SubmitEvent = named('SubmitEvent', eventClass(Event, { submitter: null }));
  const ErrorEvent = named('ErrorEvent', eventClass(Event, { message: '', filename: '', lineno: 0, colno: 0, error: null }));
  const PopStateEvent = named('PopStateEvent', eventClass(Event, { state: null }));
  const HashChangeEvent = named('HashChangeEvent', eventClass(Event, { oldURL: '', newURL: '' }));
  const MessageEvent = named('MessageEvent', eventClass(Event, { data: null, origin: '', source: null }));
  const StorageEvent = named('StorageEvent', eventClass(Event, { key: null, newValue: null, oldValue: null }));
  const ProgressEvent = named('ProgressEvent', eventClass(Event, { loaded: 0, total: 0, lengthComputable: false }));

  const inline = new Map();
  function call(target, listener, event) {
    if (typeof listener === 'function') return listener.call(target, event);
    if (listener && typeof listener.handleEvent === 'function') return listener.handleEvent(event);
  }
  function invoke(target, event, capture, always) {
    const state = event[STATE];
    state.current = target;
    const all = target[LISTENERS] && target[LISTENERS].get(event.type);
    if (all) {
      for (const item of all.slice()) {
        if (item.removed || !always && item.capture !== capture) continue;
        if (item.once) remove(target, event.type, item.listener, item.capture);
        run(call, target, item.listener, event);
        if (state.stopNow) return;
      }
    }
    if (capture && !always) return;
    let handler = target[STATE] && target[STATE]['on' + event.type];
    if (handler === undefined && target[ID]) {
      const code = $.getAttribute(target[ID], 'on' + event.type);
      if (code) {
        if (!inline.has(code)) inline.set(code, run($.compile, code, 'event') || null);
        handler = inline.get(code);
      }
    }
    if (typeof handler === 'function' && run(() => handler.call(target, event)) === false) event.preventDefault();
  }
  function fire(target, event) {
    const state = event[STATE];
    state.target = target;
    state.stop = state.stopNow = false;
    const path = [];
    for (let node = target; node; node = node[ID] ? node.parentNode : null) path.push(node);
    if (target !== window && target[ID] && path[path.length - 1] === document && event.type !== 'load') path.push(window);
    state.path = path;
    for (let i = path.length - 1; i > 0 && !state.stop; i--) { state.phase = 1; invoke(path[i], event, true, false); }
    if (!state.stop) { state.phase = 2; invoke(target, event, false, true); }
    for (let i = 1; event.bubbles && i < path.length && !state.stop; i++) { state.phase = 3; invoke(path[i], event, false, false); }
    state.phase = 0;
    state.current = null;
    return !state.prevented;
  }
  const remove = (target, type, listener, capture) => {
    const all = target[LISTENERS] && target[LISTENERS].get(type);
    const index = all ? all.findIndex(item => item.listener === listener && item.capture === capture) : -1;
    if (index >= 0) { all[index].removed = true; all.splice(index, 1); }
  };
  class EventTarget {
    addEventListener(type, listener, options) {
      if (!listener) return;
      const target = this || window, capture = typeof options === 'boolean' ? options : !!(options && options.capture);
      type = String(type);
      if (!target[LISTENERS]) Object.defineProperty(target, LISTENERS, { value: new Map() });
      if (!target[LISTENERS].has(type)) target[LISTENERS].set(type, []);
      const all = target[LISTENERS].get(type);
      if (all.some(item => item.listener === listener && item.capture === capture)) return;
      all.push({ listener, capture, once: !!(options && options.once) });
      $.listen(type);
      if (options && options.signal) options.signal.addEventListener('abort', () => remove(target, type, listener, capture));
    }
    removeEventListener(type, listener, options) { remove(this || window, String(type), listener, typeof options === 'boolean' ? options : !!(options && options.capture)); }
    dispatchEvent(event) { return fire(this || window, event); }
  }
  const handlers = 'abort beforeunload blur change click contextmenu dblclick error focus focusin focusout hashchange input invalid keydown keypress keyup load loadend loadstart message mousedown mouseenter mouseleave mousemove mouseout mouseover mouseup pagehide pageshow pointerdown pointermove pointerup popstate progress readystatechange reset resize scroll select storage submit timeout toggle touchend touchmove touchstart transitionend unload wheel animationend'.split(' ');
  const addHandlers = target => {
    for (const name of handlers) {
      Object.defineProperty(target, 'on' + name, {
        configurable: true,
        get() { return this && this[STATE] && this[STATE]['on' + name] || null; },
        set(value) {
          const self = this || window;
          if (!self[STATE]) Object.defineProperty(self, STATE, { value: {} });
          self[STATE]['on' + name] = typeof value === 'function' ? value : null;
          $.listen(name);
        },
      });
    }
  };

  // The tree. Each element has one object as long as the page is there.
  const classes = new Map(), custom = new Map();
  const wrap = (id, isMaking) => {
    if (!id) return null;
    let node = id.node;
    if (!node) {
      const kind = $.kind(id), name = kind === 1 ? $.name(id) : '';
      const Type = kind === 3 ? Text : kind === 8 ? Comment : kind === 11 ? DocumentFragment : kind === 9 ? HTMLDocument : classes.get(name) || ($.isPicture(id) ? SVGElement : HTMLElement);
      node = Object.create(Type.prototype);
      Object.defineProperty(node, ID, { value: id, writable: true, configurable: true });
      Object.defineProperty(node, STATE, { value: {} });
      id.node = node;
      if (kind === 1 && !isMaking && custom.has(name)) upgrade(node, custom.get(name));
    }
    return node;
  };
  const list = ids => {
    const result = Object.create(NodeList.prototype);
    for (let i = 0; i < ids.length; i++) result[i] = wrap(ids[i]);
    Object.defineProperty(result, 'length', { value: ids.length });
    return result;
  };
  class NodeList {
    item(index) { return this[index] || null; }
    namedItem(name) { return Array.prototype.find.call(this, node => node.id === name || node.getAttribute && node.getAttribute('name') === name) || null; }
    forEach(action, self) { Array.prototype.forEach.call(this, action, self); }
    entries() { return Array.prototype.entries.call(this); }
    keys() { return Array.prototype.keys.call(this); }
    values() { return Array.prototype.values.call(this); }
    [Symbol.iterator]() { return Array.prototype.values.call(this); }
  }
  const HTMLCollection = NodeList;

  const observers = new Set();
  let isTelling = false;
  function tell(kind, target, more) {
    for (const observer of observers) {
      const wanted = observer.targets.find(item => (item.target === target || item.options.subtree && item.target.contains(target)) && item.options[kind]);
      if (!wanted) continue;
      observer.records.push({ type: kind, target, addedNodes: [], removedNodes: [], previousSibling: null, nextSibling: null, attributeName: null, oldValue: null, ...more });
      if (!isTelling) {
        isTelling = true;
        queueMicrotask(() => {
          isTelling = false;
          for (const each of [...observers]) { const records = each.takeRecords(); if (records.length) run(each.action, records, each); }
        });
      }
    }
  }
  class MutationObserver {
    constructor(action) { this.action = action; this.targets = []; this.records = []; }
    observe(target, options = {}) {
      this.targets = this.targets.filter(item => item.target !== target);
      this.targets.push({ target, options: { ...options, attributes: options.attributes || !!options.attributeFilter || !!options.attributeOldValue } });
      observers.add(this);
    }
    disconnect() { this.targets = []; this.records = []; observers.delete(this); }
    takeRecords() { const records = this.records; this.records = []; return records; }
  }

  // Elements a page has invented itself.
  const upgrading = [];
  function upgrade(node, Type) {
    if (node[STATE].custom) return;
    node[STATE].custom = true;
    Object.setPrototypeOf(node, Type.prototype);
    upgrading.push(node);
    run(() => Reflect.construct(Type, []));
    upgrading.length = 0;
    for (const name of Type.observedAttributes || []) {
      if (node.hasAttribute(name) && node.attributeChangedCallback) run(() => node.attributeChangedCallback(name, null, node.getAttribute(name)));
    }
    if (node.isConnected) connect(node, true);
  }
  function connect(node, isIn) {
    if (node[STATE] && node[STATE].custom && !!node[STATE].isIn !== isIn) {
      node[STATE].isIn = isIn;
      const action = isIn ? node.connectedCallback : node.disconnectedCallback;
      if (action) run(() => action.call(node));
    }
  }
  function connectAll(node, isIn) {
    if (!custom.size || !node[ID] || $.kind(node[ID]) !== 1) return;
    for (const each of [node, ...node.getElementsByTagName('*')]) if (custom.has(each.localName)) { upgrade(each, custom.get(each.localName)); connect(each, isIn); }
  }

  const same = value => value instanceof Node ? value : document.createTextNode(text(value));
  const together = values => {
    if (values.length === 1) return same(values[0]);
    const all = document.createDocumentFragment();
    for (const value of values) all.appendChild(same(value));
    return all;
  };
  class Node extends EventTarget {
    get [Symbol.toStringTag]() { return this.constructor.name; }
    get nodeType() { return $.kind(this[ID]); }
    get nodeName() { const kind = this.nodeType; return kind === 1 ? this.tagName : kind === 3 ? '#text' : kind === 8 ? '#comment' : kind === 9 ? '#document' : '#document-fragment'; }
    get nodeValue() { return this instanceof CharacterData ? $.getText(this[ID]) : null; }
    set nodeValue(value) { if (this instanceof CharacterData) this.data = value; }
    get textContent() { return this.nodeType === 9 ? null : $.getText(this[ID]); }
    set textContent(value) {
      const removed = observers.size ? [...this.childNodes] : [];
      $.setText(this[ID], text(value));
      if (observers.size) tell(this instanceof CharacterData ? 'characterData' : 'childList', this, { removedNodes: removed, addedNodes: [...this.childNodes] });
    }
    get parentNode() { return wrap($.parent(this[ID])); }
    get parentElement() { const parent = this.parentNode; return parent instanceof Element ? parent : null; }
    get childNodes() { return list($.children(this[ID], false)); }
    get firstChild() { return wrap($.childAt(this[ID], 0)); }
    get lastChild() { return wrap($.childAt(this[ID], -1)); }
    get nextSibling() { return wrap($.sibling(this[ID], 1, false)); }
    get previousSibling() { return wrap($.sibling(this[ID], -1, false)); }
    get ownerDocument() { return this === document ? null : document; }
    get isConnected() { return $.contains(document[ID], this[ID]); }
    get baseURI() { return document.baseURI; }
    hasChildNodes() { return $.children(this[ID], false).length > 0; }
    contains(other) { return !!other && $.contains(this[ID], other[ID] || 0); }
    getRootNode() { let node = this; while (node.parentNode) node = node.parentNode; return node; }
    isSameNode(other) { return this === other; }
    isEqualNode(other) { return !!other && (this === other || this.nodeType === other.nodeType && $.getHtml(this[ID], true) === $.getHtml(other[ID], true)); }
    compareDocumentPosition(other) { return $.compare(this[ID], other[ID]); }
    normalize() { }
    cloneNode(isDeep) { return wrap($.copy(this[ID], !!isDeep)); }
    insertBefore(node, before) {
      if (!(node instanceof Node)) throw new TypeError('This is no node.');
      const added = node.nodeType === 11 ? [...node.childNodes] : [node], old = node.parentNode;
      $.insert(this[ID], node[ID], before ? before[ID] : 0);
      if (observers.size) { if (old && old !== this) tell('childList', old, { removedNodes: added }); tell('childList', this, { addedNodes: added, nextSibling: before || null }); }
      if (custom.size && this.isConnected) for (const each of added) connectAll(each, true);
      return node;
    }
    appendChild(node) { return this.insertBefore(node, null); }
    removeChild(node) {
      if (!node || node.parentNode !== this) throw new DOMException('The node is not a child of this one.', 'NotFoundError');
      node.remove();
      return node;
    }
    replaceChild(node, old) { this.insertBefore(node, old); return this.removeChild(old); }
    remove() {
      const parent = this.parentNode;
      if (!parent) return;
      const wasIn = custom.size && this.isConnected;
      $.remove(this[ID]);
      if (observers.size) tell('childList', parent, { removedNodes: [this] });
      if (wasIn) connectAll(this, false);
    }
    before(...values) { if (this.parentNode) this.parentNode.insertBefore(together(values), this); }
    after(...values) { if (this.parentNode) this.parentNode.insertBefore(together(values), this.nextSibling); }
    replaceWith(...values) { const parent = this.parentNode, next = this.nextSibling; if (parent) { this.remove(); parent.insertBefore(together(values), next); } }
  }
  const kinds = { ELEMENT_NODE: 1, ATTRIBUTE_NODE: 2, TEXT_NODE: 3, COMMENT_NODE: 8, DOCUMENT_NODE: 9, DOCUMENT_FRAGMENT_NODE: 11, DOCUMENT_POSITION_DISCONNECTED: 1, DOCUMENT_POSITION_PRECEDING: 2, DOCUMENT_POSITION_FOLLOWING: 4, DOCUMENT_POSITION_CONTAINS: 8, DOCUMENT_POSITION_CONTAINED_BY: 16 };
  define(Node, kinds);
  define(Node.prototype, kinds);

  class CharacterData extends Node {
    get data() { return $.getText(this[ID]); }
    set data(value) { this.textContent = value; }
    get length() { return this.data.length; }
    appendData(value) { this.data += value; }
    substringData(start, count) { return this.data.substr(start, count); }
    get nextElementSibling() { return wrap($.sibling(this[ID], 1, true)); }
    get previousElementSibling() { return wrap($.sibling(this[ID], -1, true)); }
  }
  class Text extends CharacterData {
    constructor(value) { super(); return document.createTextNode(text(value)); }
    get wholeText() { return this.data; }
    splitText(offset) { const rest = document.createTextNode(this.data.slice(offset)); this.data = this.data.slice(0, offset); if (this.parentNode) this.parentNode.insertBefore(rest, this.nextSibling); return rest; }
  }
  class Comment extends CharacterData { }

  /** What elements, documents and fragments have in common. */
  const parents = {
    get children() { return list($.children(this[ID], true)); },
    get childElementCount() { return $.children(this[ID], true).length; },
    get firstElementChild() { return wrap($.children(this[ID], true)[0]); },
    get lastElementChild() { const all = $.children(this[ID], true); return wrap(all[all.length - 1]); },
    querySelector(selector) { return wrap($.find(this[ID], text(selector), true)[0]); },
    querySelectorAll(selector) { return list($.find(this[ID], text(selector), false)); },
    getElementsByTagName(name) { return list($.find(this[ID], text(name), false)); },
    getElementsByClassName(names) { return list($.find(this[ID], text(names).trim().split(/\s+/).map(name => '.' + CSS.escape(name)).join(''), false)); },
    append(...values) { this.insertBefore(together(values), null); },
    prepend(...values) { this.insertBefore(together(values), this.firstChild); },
    replaceChildren(...values) { this.textContent = ''; if (values.length) this.append(...values); },
  };
  class DocumentFragment extends Node {
    constructor() { super(); return document.createDocumentFragment(); }
    getElementById(id) { return this.querySelector('#' + CSS.escape(id)); }
    get innerHTML() { return $.getHtml(this[ID], false); }
    set innerHTML(value) { $.setHtml(this[ID], text(value)); }
  }
  define(DocumentFragment.prototype, parents);

  class DOMTokenList {
    constructor(node, name) { Object.defineProperty(this, STATE, { value: { node, name } }); }
    get value() { return this[STATE].node.getAttribute(this[STATE].name) || ''; }
    set value(value) { this[STATE].node.setAttribute(this[STATE].name, value); }
    get length() { return read(this).length; }
    item(index) { return read(this)[index] || null; }
    contains(name) { return read(this).includes(String(name)); }
    add(...names) { const all = read(this), more = names.map(String).filter(name => name && !all.includes(name)); if (more.length) this.value = [...all, ...more].join(' '); }
    remove(...names) { const all = read(this), rest = all.filter(name => !names.includes(name)); if (rest.length !== all.length) this.value = rest.join(' '); }
    toggle(name, force) { const has = this.contains(name), wanted = force === undefined ? !has : !!force; if (wanted && !has) this.add(name); else if (!wanted && has) this.remove(name); return wanted; }
    replace(old, name) { if (!this.contains(old)) return false; this.value = read(this).map(each => each === old ? name : each).join(' '); return true; }
    forEach(action, self) { read(this).forEach(action, self); }
    entries() { return read(this).entries(); }
    keys() { return read(this).keys(); }
    values() { return read(this).values(); }
    [Symbol.iterator]() { return read(this).values(); }
    toString() { return this.value; }
  }
  const read = tokens => tokens.value.split(/\s+/).filter(Boolean);

  const dashed = name => name.startsWith('--') ? name : name === 'cssFloat' ? 'float' : name.replace(/[A-Z]/g, letter => '-' + letter.toLowerCase());
  const camel = name => name.replace(/-([a-z])/g, (_, letter) => letter.toUpperCase());
  const readStyle = node => {
    const result = new Map();
    for (const part of (node.getAttribute('style') || '').split(/;(?![^(]*\))/)) {
      const colon = part.indexOf(':');
      if (colon > 0) result.set(part.slice(0, colon).trim().toLowerCase(), part.slice(colon + 1).trim());
    }
    return result;
  };
  const styleMethods = {
    getPropertyValue(name) { return (readStyle(this[STATE].node).get(name.toLowerCase()) || '').replace(/\s*!important$/, ''); },
    getPropertyPriority(name) { return /!important$/.test(readStyle(this[STATE].node).get(name.toLowerCase()) || '') ? 'important' : ''; },
    setProperty(name, value, priority) {
      const node = this[STATE].node, all = readStyle(node);
      if (value === null || value === undefined || value === '') all.delete(name.toLowerCase());
      else all.set(name.toLowerCase(), String(value) + (priority ? ' !important' : ''));
      const joined = [...all].map(([key, each]) => `${key}: ${each};`).join(' ');
      if (joined !== (node.getAttribute('style') || '')) node.setAttribute('style', joined);
    },
    removeProperty(name) { const old = this.getPropertyValue(name); this.setProperty(name, ''); return old; },
    item(index) { return [...readStyle(this[STATE].node).keys()][index] || ''; },
  };
  const createStyle = node => new Proxy(Object.assign(Object.create(styleMethods), { [STATE]: { node } }), {
    get(target, name) {
      if (typeof name === 'symbol' || name in styleMethods) return target[name];
      if (name === 'cssText') return node.getAttribute('style') || '';
      if (name === 'length') return readStyle(node).size;
      return target.getPropertyValue(dashed(name));
    },
    set(target, name, value) { if (name === 'cssText') node.setAttribute('style', text(value)); else target.setProperty(dashed(String(name)), value); return true; },
    has(target, name) { return typeof name === 'string'; },
  });
  const createData = node => new Proxy({}, {
    get(_, name) { return typeof name === 'string' ? node.getAttribute('data-' + dashed(name)) ?? undefined : undefined; },
    set(_, name, value) { node.setAttribute('data-' + dashed(name), value); return true; },
    has(_, name) { return node.hasAttribute('data-' + dashed(name)); },
    deleteProperty(_, name) { node.removeAttribute('data-' + dashed(name)); return true; },
    ownKeys() { return node.getAttributeNames().filter(name => name.startsWith('data-')).map(name => camel(name.slice(5))); },
    getOwnPropertyDescriptor(_, name) { return node.hasAttribute('data-' + dashed(name)) ? { value: node.getAttribute('data-' + dashed(name)), enumerable: true, configurable: true, writable: true } : undefined; },
  });
  const createRect = ([x, y, width, height]) => ({ x, y, width, height, left: x, top: y, right: x + width, bottom: y + height, toJSON() { return { x, y, width, height }; } });

  class Element extends Node {
    get localName() { return $.name(this[ID]); }
    get tagName() { return $.isPicture(this[ID]) ? this.localName : this.localName.toUpperCase(); }
    get namespaceURI() { return $.isPicture(this[ID]) ? 'http://www.w3.org/2000/svg' : 'http://www.w3.org/1999/xhtml'; }
    get attributes() {
      const all = $.getAttributeNames(this[ID]).map(name => ({ name, localName: name, value: this.getAttribute(name), specified: true, ownerElement: this }));
      all.getNamedItem = name => all.find(each => each.name === name) || null;
      all.item = index => all[index] || null;
      for (const each of all) if (!(each.name in all)) Object.defineProperty(all, each.name, { value: each });
      return all;
    }
    getAttribute(name) { return $.getAttribute(this[ID], String(name).toLowerCase()); }
    getAttributeNames() { return $.getAttributeNames(this[ID]); }
    getAttributeNode(name) { return this.attributes.getNamedItem(name); }
    getAttributeNS(_, name) { return this.getAttribute(name); }
    hasAttribute(name) { return this.getAttribute(name) !== null; }
    hasAttributes() { return this.getAttributeNames().length > 0; }
    setAttribute(name, value) { change(this, String(name).toLowerCase(), text(value === null || value === undefined ? String(value) : value)); }
    setAttributeNS(_, name, value) { this.setAttribute(String(name).split(':').pop(), value); }
    removeAttribute(name) { change(this, String(name).toLowerCase(), null); }
    removeAttributeNS(_, name) { this.removeAttribute(name); }
    toggleAttribute(name, force) { const wanted = force === undefined ? !this.hasAttribute(name) : !!force; if (wanted) { if (!this.hasAttribute(name)) this.setAttribute(name, ''); } else this.removeAttribute(name); return wanted; }
    get classList() { return this[STATE].classes || (this[STATE].classes = new DOMTokenList(this, 'class')); }
    set classList(value) { this.className = value; }
    get innerHTML() { return $.getHtml(this[ID], false); }
    set innerHTML(value) {
      const removed = observers.size ? [...this.childNodes] : [];
      $.setHtml(this[ID], text(value));
      if (observers.size) tell('childList', this, { removedNodes: removed, addedNodes: [...this.childNodes] });
      if (custom.size) for (const child of this.children) connectAll(child, true);
    }
    get outerHTML() { return $.getHtml(this[ID], true); }
    set outerHTML(value) { this.insertAdjacentHTML('beforebegin', value); this.remove(); }
    insertAdjacentHTML(place, html) { const piece = document.createDocumentFragment(); piece.innerHTML = html; this.insertAdjacentElement(place, piece); }
    insertAdjacentText(place, value) { this.insertAdjacentElement(place, document.createTextNode(text(value))); }
    insertAdjacentElement(place, node) {
      switch (String(place).toLowerCase()) {
        case 'beforebegin': this.before(node); break;
        case 'afterbegin': this.prepend(node); break;
        case 'beforeend': this.append(node); break;
        case 'afterend': this.after(node); break;
      }
      return node;
    }
    get nextElementSibling() { return wrap($.sibling(this[ID], 1, true)); }
    get previousElementSibling() { return wrap($.sibling(this[ID], -1, true)); }
    matches(selector) { return $.matches(this[ID], text(selector)); }
    webkitMatchesSelector(selector) { return this.matches(selector); }
    closest(selector) { for (let node = this; node instanceof Element; node = node.parentNode) if (node.matches(selector)) return node; return null; }
    getBoundingClientRect() { return createRect($.getRoom(this[ID], true)); }
    getClientRects() { return [this.getBoundingClientRect()]; }
    get clientWidth() { return this === document.documentElement ? $.view()[1] : Math.round($.getRoom(this[ID], false)[2]); }
    get clientHeight() { return this === document.documentElement ? $.view()[2] : Math.round($.getRoom(this[ID], false)[3]); }
    get clientLeft() { return 0; }
    get clientTop() { return 0; }
    get scrollWidth() { return this.clientWidth; }
    get scrollHeight() { return this === document.documentElement || this === document.body ? $.view()[3] : this.clientHeight; }
    get scrollTop() { return this === document.documentElement || this === document.body ? $.view()[0] : 0; }
    set scrollTop(value) { if (this === document.documentElement || this === document.body) $.scroll(0, Number(value) || 0); }
    get scrollLeft() { return 0; }
    set scrollLeft(value) { }
    scrollIntoView() { $.scroll(this[ID], 0); }
    scrollTo() { }
    scroll() { }
    scrollBy() { }
    attachShadow() { this[STATE].shadow = this; return this; }
    get shadowRoot() { return this[STATE].shadow || null; }
    get host() { return this; }
    animate() { return { finished: Promise.resolve(), cancel() { }, play() { }, pause() { }, finish() { }, addEventListener() { }, onfinish: null }; }
    getAnimations() { return []; }
    setPointerCapture() { }
    releasePointerCapture() { }
    requestFullscreen() { return Promise.reject(new TypeError('There is no full screen for pages.')); }
  }
  define(Element.prototype, parents);
  function change(node, name, value) {
    const old = observers.size || node[STATE].custom ? node.getAttribute(name) : null;
    $.setAttribute(node[ID], name, value);
    if (observers.size) tell('attributes', node, { attributeName: name, oldValue: old });
    if (node[STATE].custom && node.attributeChangedCallback && (node.constructor.observedAttributes || []).includes(name)) run(() => node.attributeChangedCallback(name, old, value));
  }

  /** Properties that only show an attribute. */
  const reflect = (Type, names, kind = 'text') => {
    for (const item of names.split(' ')) {
      const [property, attribute = property.toLowerCase()] = item.split(':');
      Object.defineProperty(Type.prototype, property, {
        configurable: true,
        get() {
          const value = this.getAttribute(attribute);
          return kind === 'flag' ? value !== null : kind === 'number' ? parseInt(value, 10) || 0 : kind === 'link' ? value === null ? '' : resolve(value) : value || '';
        },
        set(value) { if (kind === 'flag') this.toggleAttribute(attribute, !!value); else this.setAttribute(attribute, value); },
      });
    }
  };
  const resolve = link => { const parts = $.parseUrl(text(link), document.baseURI); return parts ? parts[0] : text(link); };
  reflect(Element, 'id className:class slot');

  class HTMLElement extends Element {
    constructor() {
      super();
      if (upgrading.length) return upgrading.pop();
      for (const [name, Type] of custom) {
        if (Type === new.target) {
          const node = wrap($.create(name), true);
          Object.setPrototypeOf(node, Type.prototype);
          node[STATE].custom = true;
          return node;
        }
      }
      throw new TypeError('Illegal constructor');
    }
    get style() { return this[STATE].style || (this[STATE].style = createStyle(this)); }
    set style(value) { this.setAttribute('style', value); }
    get dataset() { return this[STATE].data || (this[STATE].data = createData(this)); }
    get innerText() { return this.textContent; }
    set innerText(value) { this.textContent = value; }
    get outerText() { return this.textContent; }
    get offsetWidth() { return Math.round($.getRoom(this[ID], false)[2]); }
    get offsetHeight() { return Math.round($.getRoom(this[ID], false)[3]); }
    get offsetLeft() { return Math.round($.getRoom(this[ID], false)[0]); }
    get offsetTop() { return Math.round($.getRoom(this[ID], false)[1]); }
    get offsetParent() { return this.offsetWidth || this.offsetHeight ? document.body : null; }
    get tabIndex() { const value = this.getAttribute('tabindex'); return value === null ? /^(a|button|input|select|textarea)$/.test(this.localName) ? 0 : -1 : parseInt(value, 10) || 0; }
    set tabIndex(value) { this.setAttribute('tabindex', value); }
    get isContentEditable() { return false; }
    click() { $.click(this[ID]); }
    focus() { $.focus(this[ID]); }
    blur() { $.focus(0); }
  }
  reflect(HTMLElement, 'title lang dir accessKey role');
  reflect(HTMLElement, 'hidden inert', 'flag');
  class SVGElement extends HTMLElement { getBBox() { return createRect([0, 0, 0, 0]); } }

  const element = (names, methods = {}, base = HTMLElement) => {
    const Type = class extends base { };
    define(Type.prototype, methods);
    const [title, ...tags] = names.split(' ');
    named(title, Type);
    for (const tag of tags) classes.set(tag, Type);
    window[title] = Type;
    return Type;
  };
  const part = index => ({ get() { const parts = $.parseUrl(this.href, document.baseURI); return parts ? parts[index] : ''; }, configurable: true });
  const linkParts = { origin: part(1), protocol: part(2), host: part(3), hostname: part(4), port: part(5), pathname: part(6), search: part(7), hash: part(8) };
  const Anchor = element('HTMLAnchorElement a area', { toString() { return this.href; }, get text() { return this.textContent; } });
  Object.defineProperties(Anchor.prototype, linkParts);
  reflect(Anchor, 'target rel download type');
  reflect(Anchor, 'href', 'link');
  const Picture = element('HTMLImageElement img', {
    get complete() { return true; }, get naturalWidth() { return this.offsetWidth; }, get naturalHeight() { return this.offsetHeight; }, get currentSrc() { return this.src; }, decode() { return Promise.resolve(); },
  });
  reflect(Picture, 'alt srcset sizes loading');
  reflect(Picture, 'src', 'link');
  reflect(Picture, 'width height', 'number');
  const Script = element('HTMLScriptElement script', { get text() { return this.textContent; }, set text(value) { this.textContent = value; } });
  reflect(Script, 'type charset crossOrigin integrity nonce');
  reflect(Script, 'src', 'link');
  reflect(Script, 'async defer noModule', 'flag');
  const Link = element('HTMLLinkElement link', { get sheet() { return null; } });
  reflect(Link, 'rel type media as');
  reflect(Link, 'href', 'link');
  const Style = element('HTMLStyleElement style', {
    get sheet() {
      const node = this;
      return { cssRules: [], insertRule(rule) { node.append(rule); return 0; }, deleteRule() { }, addRule(selector, rule) { node.append(`${selector}{${rule}}`); } };
    },
  });
  reflect(Style, 'media type');
  const Meta = element('HTMLMetaElement meta');
  reflect(Meta, 'name content httpEquiv:http-equiv');
  element('HTMLTemplateElement template', { get content() { return wrap($.getContent(this[ID])); } });
  for (const names of ['HTMLHtmlElement html', 'HTMLHeadElement head', 'HTMLBodyElement body', 'HTMLDivElement div', 'HTMLSpanElement span', 'HTMLParagraphElement p', 'HTMLHeadingElement h1 h2 h3 h4 h5 h6', 'HTMLUListElement ul', 'HTMLOListElement ol',
    'HTMLLIElement li', 'HTMLPreElement pre', 'HTMLTitleElement title', 'HTMLFieldSetElement fieldset', 'HTMLLegendElement legend', 'HTMLTableCellElement td th', 'HTMLSlotElement slot', 'HTMLUnknownElement']) element(names);
  const Details = element('HTMLDetailsElement details');
  reflect(Details, 'open', 'flag');
  const Dialog = element('HTMLDialogElement dialog', {
    show() { this.open = true; }, showModal() { this.open = true; },
    close(value) { if (!this.open) return; if (value !== undefined) this.returnValue = value; this.open = false; fire(this, new Event('close')); },
  });
  reflect(Dialog, 'open', 'flag');
  const frame = element('HTMLIFrameElement iframe', { get contentWindow() { return null; }, get contentDocument() { return null; } });
  reflect(frame, 'src', 'link');
  const silent = { play() { return Promise.reject(new DOMException('There is no player for this.', 'NotSupportedError')); }, pause() { }, load() { }, canPlayType() { return ''; }, get paused() { return true; } };
  element('HTMLVideoElement video', silent);
  element('HTMLAudioElement audio', silent);
  element('HTMLCanvasElement canvas', { getContext() { return null; }, toDataURL() { return 'data:,'; } });
  element('HTMLTableElement table', {
    get rows() { return this.querySelectorAll('tr'); }, get tBodies() { return this.querySelectorAll('tbody'); },
    insertRow(index = -1) { const row = document.createElement('tr'), all = this.rows, home = this.tBodies[0] || this; if (index < 0 || index >= all.length) home.append(row); else all[index].before(row); return row; },
    deleteRow(index) { const all = this.rows; all[index < 0 ? all.length - 1 : index]?.remove(); },
  });
  element('HTMLTableSectionElement tbody thead tfoot', { get rows() { return this.querySelectorAll('tr'); } });
  element('HTMLTableRowElement tr', {
    get cells() { return this.children; }, get rowIndex() { const table = this.closest('table'); return table ? [...table.rows].indexOf(this) : -1; },
    insertCell(index = -1) { const cell = document.createElement('td'), all = this.children; if (index < 0 || index >= all.length) this.append(cell); else all[index].before(cell); return cell; },
    deleteCell(index) { this.children[index]?.remove(); },
  });

  // Forms.
  const field = {
    get form() { return wrap($.getForm(this[ID])); },
    get value() { return $.getValue(this[ID]); },
    set value(value) { $.setValue(this[ID], text(value)); },
    get defaultValue() { return this.getAttribute('value') || ''; },
    set defaultValue(value) { this.setAttribute('value', value); },
    get labels() { return this.id ? document.querySelectorAll(`label[for="${this.id}"]`) : list([]); },
    get willValidate() { return true; },
    get validity() { const valid = this.checkValidity(); return { valid, valueMissing: !valid, customError: !!this[STATE].problem }; },
    get validationMessage() { return this[STATE].problem || (this.checkValidity() ? '' : 'Please fill out this field.'); },
    checkValidity() { return !this[STATE].problem && $.isValid(this[ID]); },
    reportValidity() { const valid = this.checkValidity(); if (!valid) { fire(this, new Event('invalid', { cancelable: true })); this.focus(); } return valid; },
    setCustomValidity(problem) { this[STATE].problem = text(problem); },
    select() { this.focus(); },
    setSelectionRange() { }, get selectionStart() { return this.value.length; }, set selectionStart(value) { }, get selectionEnd() { return this.value.length; }, set selectionEnd(value) { },
  };
  const Input = element('HTMLInputElement input', {
    get checked() { return $.isChosen(this[ID]); }, set checked(value) { $.choose(this[ID], !!value); }, get defaultChecked() { return this.hasAttribute('checked'); }, set defaultChecked(value) { this.toggleAttribute('checked', !!value); },
    get type() { return (this.getAttribute('type') || 'text').toLowerCase(); }, set type(value) { this.setAttribute('type', value); },
    get valueAsNumber() { return parseFloat(this.value); }, set valueAsNumber(value) { this.value = value; }, get files() { return []; }, indeterminate: false,
    stepUp(count = 1) { this.value = (parseFloat(this.value) || 0) + count * (parseFloat(this.step) || 1); }, stepDown(count = 1) { this.stepUp(-count); },
  });
  const Area = element('HTMLTextAreaElement textarea', { get type() { return 'textarea'; }, get textLength() { return this.value.length; } });
  const Button = element('HTMLButtonElement button', { get type() { return (this.getAttribute('type') || 'submit').toLowerCase(); }, set type(value) { this.setAttribute('type', value); } });
  const Select = element('HTMLSelectElement select', {
    get type() { return this.multiple ? 'select-multiple' : 'select-one'; }, get options() { const all = this.querySelectorAll('option'); define(all, { add: (option, before) => this.add(option, before) }); return all; },
    get length() { return this.options.length; }, get selectedOptions() { return list([...this.options].filter(option => option.selected).map(option => option[ID])); },
    get selectedIndex() { return [...this.options].findIndex(option => option.selected); },
    set selectedIndex(index) { [...this.options].forEach((option, i) => { if (i === Number(index)) $.choose(option[ID], true); }); },
    add(option, before) { this.insertBefore(option, typeof before === 'number' ? this.options[before] || null : before || null); }, item(index) { return this.options[index] || null; },
  });
  const Option = element('HTMLOptionElement option', {
    get selected() { return $.isChosen(this[ID]); }, set selected(value) { $.choose(this[ID], !!value); }, get value() { return $.getValue(this[ID]); }, set value(value) { this.setAttribute('value', value); },
    get text() { return this.textContent.trim(); }, set text(value) { this.textContent = value; }, get index() { const parent = this.closest('select'); return parent ? [...parent.options].indexOf(this) : 0; }, get form() { return wrap($.getForm(this[ID])); },
  });
  const Label = element('HTMLLabelElement label', { get control() { return wrap($.getLabelled(this[ID])); }, get form() { return wrap($.getForm(this[ID])); } });
  const Form = element('HTMLFormElement form', {
    get elements() { const all = list($.getFields(this[ID])); for (const each of [...all]) for (const name of [each.id, each.getAttribute('name')]) if (name && !(name in all)) Object.defineProperty(all, name, { value: each, configurable: true }); return all; },
    get length() { return this.elements.length; }, get action() { const value = this.getAttribute('action'); return value ? resolve(value) : document.URL; }, set action(value) { this.setAttribute('action', value); },
    get method() { return (this.getAttribute('method') || 'get').toLowerCase(); }, set method(value) { this.setAttribute('method', value); },
    submit() { $.submit(this[ID], 0); }, requestSubmit(button) { $.requestSubmit(this[ID], button ? button[ID] : 0); }, reset() { if (fire(this, new Event('reset', { bubbles: true, cancelable: true }))) $.reset(this[ID]); },
    checkValidity() { return [...this.elements].every(each => !each.checkValidity || each.checkValidity()); }, reportValidity() { return [...this.elements].every(each => !each.reportValidity || each.reportValidity()); },
    [Symbol.iterator]() { return this.elements[Symbol.iterator](); },
  });
  for (const Type of [Input, Area, Button, Select]) {
    for (const name of Object.getOwnPropertyNames(field)) if (!(Type === Button && name === 'value')) Object.defineProperty(Type.prototype, name, { ...Object.getOwnPropertyDescriptor(field, name), enumerable: false, configurable: true });
    reflect(Type, 'name placeholder pattern min max step autocomplete');
    reflect(Type, 'disabled required readOnly multiple autofocus', 'flag');
  }
  reflect(Button, 'value');
  Object.defineProperty(Select.prototype, 'value', { configurable: true, get() { return $.getValue(this[ID]); }, set(value) { const wanted = [...this.options].find(option => option.value === text(value)); if (wanted) $.choose(wanted[ID], true); } });
  for (const Type of [Input, Area]) Object.defineProperty(Type.prototype, 'maxLength', { configurable: true, get() { const value = parseInt(this.getAttribute('maxlength'), 10); return value >= 0 ? value : -1; }, set(value) { this.setAttribute('maxlength', value); } });
  reflect(Option, 'disabled defaultSelected:selected', 'flag');
  reflect(Option, 'label');
  reflect(Label, 'htmlFor:for');
  reflect(Form, 'name target enctype');
  reflect(Form, 'noValidate', 'flag');

  // The document.
  class Document extends Node {
    get documentElement() { return wrap($.root()); }
    get head() { return this.querySelector('head'); }
    get body() { return wrap($.body()); }
    get title() { return $.getTitle(); }
    set title(value) { $.setTitle(text(value)); }
    get URL() { return location.href; }
    get documentURI() { return location.href; }
    get baseURI() { return $.base(); }
    get domain() { return location.hostname; }
    get referrer() { return ''; }
    get location() { return location; }
    set location(value) { location.href = value; }
    get defaultView() { return window; }
    get cookie() { return $.getCookies(); }
    set cookie(value) { $.setCookie(text(value)); }
    get readyState() { return $.readyState(); }
    get currentScript() { return wrap($.currentScript()); }
    get activeElement() { return wrap($.focused()) || this.body; }
    get hidden() { return false; }
    get visibilityState() { return 'visible'; }
    get compatMode() { return 'CSS1Compat'; }
    get characterSet() { return 'UTF-8'; }
    get contentType() { return 'text/html'; }
    get doctype() { return { name: 'html', publicId: '', systemId: '' }; }
    get forms() { return this.querySelectorAll('form'); }
    get images() { return this.querySelectorAll('img'); }
    get links() { return this.querySelectorAll('a[href]'); }
    get scripts() { return this.querySelectorAll('script'); }
    get styleSheets() { return []; }
    get scrollingElement() { return this.documentElement; }
    get fonts() { return { ready: Promise.resolve(), load: () => Promise.resolve([]), check: () => true, add() { }, addEventListener() { } }; }
    get implementation() { return { createHTMLDocument: () => new DOMParser().parseFromString('', 'text/html'), hasFeature: () => true }; }
    createElement(name) { return wrap($.create(String(name).toLowerCase())); }
    createElementNS(space, name) { return wrap($.create(String(name).toLowerCase())); }
    createTextNode(value) { return wrap($.createText(text(value))); }
    createComment(value) { return wrap($.createComment(text(value))); }
    createDocumentFragment() { return wrap($.createFragment()); }
    createEvent(kind) { const Type = /mouse/i.test(kind) ? MouseEvent : /custom/i.test(kind) ? CustomEvent : /key/i.test(kind) ? KeyboardEvent : Event; return new Type(''); }
    createRange() { return { selectNodeContents() { }, setStart() { }, setEnd() { }, collapse() { }, getBoundingClientRect: () => createRect([0, 0, 0, 0]), createContextualFragment: html => { const piece = document.createDocumentFragment(); piece.innerHTML = html; return piece; } }; }
    createTreeWalker(root, show = -1, filter = null) {
      const all = [root, ...walk(root)].filter(node => (show === -1 || show & 1 << node.nodeType - 1) && (node === root || !filter || (filter.acceptNode || filter)(node) === 1));
      let index = 0;
      return { root, get currentNode() { return all[index]; }, nextNode() { return index + 1 < all.length ? all[++index] : null; }, previousNode() { return index > 0 ? all[--index] : null; } };
    }
    getElementById(id) { return wrap($.getById(this[ID], text(id))); }
    getElementsByName(name) { return this.querySelectorAll(`[name="${text(name)}"]`); }
    elementFromPoint(x, y) { return wrap($.findAt(Number(x), Number(y))); }
    importNode(node, isDeep) { return node.cloneNode(isDeep); }
    adoptNode(node) { node.remove(); return node; }
    hasFocus() { return true; }
    execCommand() { return false; }
    getSelection() { return getSelection(); }
    open() { return this; }
    close() { }
    write(...values) { $.write(values.map(text).join('')); }
    writeln(...values) { $.write(values.map(text).join('') + '\n'); }
  }
  function* walk(node) { for (const child of node.childNodes) { yield child; yield* walk(child); } }
  define(Document.prototype, parents);
  class HTMLDocument extends Document { }
  const document = wrap($.document());
  class DOMParser {
    parseFromString(source) {
      const id = $.parse(text(source)), result = wrap(id), find = name => result.querySelector(name);
      return define(result, { get documentElement() { return find('html'); }, get body() { return find('body'); }, get head() { return find('head'); }, get title() { return find('title')?.textContent || ''; } });
    }
  }
  class XMLSerializer { serializeToString(node) { return node.outerHTML || node.textContent; } }

  // Addresses.
  class URLSearchParams {
    constructor(init = '') {
      Object.defineProperty(this, STATE, { value: { pairs: [], changed: null } });
      const pairs = this[STATE].pairs;
      if (typeof init === 'string') {
        const decode = value => { try { return decodeURIComponent(value.replace(/\+/g, ' ')); } catch { return value; } };
        for (const item of init.replace(/^\?/, '').split('&')) if (item) { const mark = item.indexOf('='); pairs.push(mark < 0 ? [decode(item), ''] : [decode(item.slice(0, mark)), decode(item.slice(mark + 1))]); }
      } else if (init && typeof init[Symbol.iterator] === 'function') for (const [name, value] of init) pairs.push([String(name), String(value)]);
      else for (const name in init) pairs.push([name, String(init[name])]);
    }
    get(name) { const found = this[STATE].pairs.find(pair => pair[0] === name); return found ? found[1] : null; }
    getAll(name) { return this[STATE].pairs.filter(pair => pair[0] === name).map(pair => pair[1]); }
    has(name) { return this[STATE].pairs.some(pair => pair[0] === name); }
    append(name, value) { this[STATE].pairs.push([String(name), String(value)]); touch(this); }
    set(name, value) { const pairs = this[STATE].pairs, index = pairs.findIndex(pair => pair[0] === name); this[STATE].pairs = pairs.filter((pair, i) => pair[0] !== name || i === index); if (index < 0) this[STATE].pairs.push([name, String(value)]); else this[STATE].pairs.find(pair => pair[0] === name)[1] = String(value); touch(this); }
    delete(name) { this[STATE].pairs = this[STATE].pairs.filter(pair => pair[0] !== name); touch(this); }
    sort() { this[STATE].pairs.sort((a, b) => a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0); touch(this); }
    forEach(action, self) { for (const [name, value] of this) action.call(self, value, name, this); }
    keys() { return this[STATE].pairs.map(pair => pair[0]).values(); }
    values() { return this[STATE].pairs.map(pair => pair[1]).values(); }
    entries() { return this[STATE].pairs.map(pair => pair.slice()).values(); }
    [Symbol.iterator]() { return this.entries(); }
    get size() { return this[STATE].pairs.length; }
    toString() { return $.encodeForm(this[STATE].pairs.flat()); }
  }
  const touch = params => { if (params[STATE].changed) params[STATE].changed(); };
  class URL {
    constructor(link, base) {
      const parts = $.parseUrl(text(link), base === undefined ? '' : text(base));
      if (!parts) throw new TypeError(`Invalid URL: ${link}`);
      Object.defineProperty(this, STATE, { value: { parts } });
      const params = new URLSearchParams(parts[7]);
      params[STATE].changed = () => { this.search = params.toString(); };
      Object.defineProperty(this, 'searchParams', { value: params, enumerable: true });
    }
    get href() { return this[STATE].parts[0]; }
    set href(value) { this[STATE].parts = $.parseUrl(text(value), '') || this[STATE].parts; }
    get origin() { return this[STATE].parts[1]; }
    toString() { return this.href; }
    toJSON() { return this.href; }
    static canParse(link, base) { return !!$.parseUrl(text(link), base === undefined ? '' : text(base)); }
    static createObjectURL() { return 'blob:null'; }
    static revokeObjectURL() { }
  }
  ['protocol', 'host', 'hostname', 'port', 'pathname', 'search', 'hash'].forEach((name, index) => Object.defineProperty(URL.prototype, name, {
    configurable: true,
    get() { return this[STATE].parts[index + 2]; },
    set(value) {
      const parts = this[STATE].parts.slice();
      value = text(value);
      if (name === 'search' && value && value[0] !== '?') value = '?' + value;
      if (name === 'hash' && value && value[0] !== '#') value = '#' + value;
      if (name === 'host' || name === 'hostname' || name === 'port') { const host = name === 'port' ? parts[4] : value, port = name === 'port' ? value : name === 'hostname' ? parts[5] : ''; parts[3] = port ? `${host}:${port}` : host; } else parts[index + 2] = value;
      this[STATE].parts = $.parseUrl(`${parts[2]}//${parts[3]}${parts[6]}${parts[7]}${parts[8]}`, '') || this[STATE].parts;
    },
  }));

  const location = define({}, {
    get href() { return $.address(); }, set href(value) { $.go(resolve(value), false); },
    assign(value) { $.go(resolve(value), false); }, replace(value) { $.go(resolve(value), true); }, reload() { $.reload(); }, toString() { return this.href; },
  });
  ['origin', 'protocol', 'host', 'hostname', 'port', 'pathname', 'search', 'hash'].forEach((name, index) => Object.defineProperty(location, name, {
    get() { return $.parseUrl($.address(), '')[index + 1]; },
    set(value) { const url = new URL($.address()); url[name] = value; $.go(url.href, false); },
  }));
  let historyState = null;
  const history = define({}, {
    get length() { return $.historyLength(); }, get state() { return historyState; }, scrollRestoration: 'auto',
    pushState(state, _, link) { rename(state, link, false); }, replaceState(state, _, link) { rename(state, link, true); },
    back() { $.move(-1); }, forward() { $.move(1); }, go(count) { if (count) $.move(Number(count)); else $.reload(); },
  });
  function rename(state, link, isInPlace) {
    const kept = state === undefined || state === null ? null : JSON.stringify(state);
    $.rename(link === undefined || link === null ? $.address() : resolve(link), kept, isInPlace);
    historyState = kept === null ? null : JSON.parse(kept);
  }

  // The network.
  class Headers {
    constructor(init) { Object.defineProperty(this, STATE, { value: new Map() }); if (init) for (const [name, value] of init instanceof Headers || Array.isArray(init) ? init : Object.entries(init)) this.append(name, value); }
    get(name) { return this[STATE].get(String(name).toLowerCase()) ?? null; }
    has(name) { return this[STATE].has(String(name).toLowerCase()); }
    set(name, value) { this[STATE].set(String(name).toLowerCase(), String(value)); }
    append(name, value) { const old = this.get(name); this.set(name, old === null ? value : `${old}, ${value}`); }
    delete(name) { this[STATE].delete(String(name).toLowerCase()); }
    forEach(action, self) { for (const [name, value] of this) action.call(self, value, name, this); }
    keys() { return this[STATE].keys(); }
    values() { return this[STATE].values(); }
    entries() { return this[STATE].entries(); }
    [Symbol.iterator]() { return this[STATE].entries(); }
  }
  class FormData {
    constructor(form, button) { Object.defineProperty(this, STATE, { value: { pairs: [] } }); if (form) { const all = $.collect(form[ID], button ? button[ID] : 0); for (let i = 0; i < all.length; i += 2) this[STATE].pairs.push([all[i], all[i + 1]]); } }
  }
  for (const name of ['get', 'getAll', 'has', 'append', 'set', 'delete', 'forEach', 'keys', 'values', 'entries', Symbol.iterator]) Object.defineProperty(FormData.prototype, name, { value: URLSearchParams.prototype[name], configurable: true });
  const pack = (body, headers) => {
    if (body === null || body === undefined) return null;
    const type = value => { if (!headers.has('content-type')) headers.set('content-type', value); };
    if (body instanceof URLSearchParams || body instanceof FormData) { type('application/x-www-form-urlencoded;charset=UTF-8'); return $.encodeForm(body[STATE].pairs.flat()); }
    if (body instanceof Blob) { if (body.type) type(body.type); return body[STATE]; }
    type('text/plain;charset=UTF-8');
    return ArrayBuffer.isView(body) || body instanceof ArrayBuffer ? new TextDecoder().decode(body) : String(body);
  };
  class Blob {
    constructor(parts = [], options = {}) { Object.defineProperty(this, STATE, { value: parts.map(item => item instanceof Blob ? item[STATE] : String(item)).join('') }); this.type = options.type || ''; }
    get size() { return this[STATE].length; }
    text() { return Promise.resolve(this[STATE]); }
    arrayBuffer() { return Promise.resolve(new TextEncoder().encode(this[STATE]).buffer); }
  }
  class Response {
    constructor(body = '', init = {}) { this[STATE] = body === null ? '' : body instanceof Blob ? body[STATE] : String(body); this.status = init.status ?? 200; this.statusText = init.statusText ?? ''; this.headers = new Headers(init.headers); this.url = init.url || ''; this.redirected = !!init.redirected; this.type = 'basic'; this.bodyUsed = false; this.body = null; }
    get ok() { return this.status >= 200 && this.status < 300; }
    text() { if (this.bodyUsed) return Promise.reject(new TypeError('The body was read already.')); this.bodyUsed = true; return Promise.resolve(this[STATE]); }
    json() { return this.text().then(JSON.parse); }
    blob() { return this.text().then(body => new Blob([body], { type: this.headers.get('content-type') || '' })); }
    arrayBuffer() { return this.text().then(body => new TextEncoder().encode(body).buffer); }
    clone() { return new Response(this[STATE], this); }
  }
  class Request {
    constructor(input, init = {}) { const from = input instanceof Request ? input : {}; this.url = input instanceof Request ? input.url : resolve(input); this.method = (init.method || from.method || 'GET').toUpperCase(); this.headers = new Headers(init.headers || from.headers); this.body = init.body ?? from.body ?? null; this.credentials = init.credentials || from.credentials || 'same-origin'; this.signal = init.signal || from.signal || null; }
  }
  const fetch = (input, init) => new Promise((done, fail) => {
    const request = new Request(input, init), body = pack(request.body, request.headers);
    if (request.signal && request.signal.aborted) { fail(request.signal.reason); return; }
    let isOver = false;
    if (request.signal) request.signal.addEventListener('abort', () => { if (!isOver) { isOver = true; fail(request.signal.reason); } });
    $.request(request.method, request.url, [...request.headers].flat(), body, request.credentials !== 'omit', (status, words, url, headers, content) => {
      if (isOver) return;
      isOver = true;
      if (!status) { fail(new TypeError(`Failed to fetch: ${words}`)); return; }
      const all = new Headers();
      for (let i = 0; i < headers.length; i += 2) all.set(headers[i], headers[i + 1]);
      done(new Response(content, { status, statusText: words, headers: all, url, redirected: url !== request.url }));
    });
  });
  class XMLHttpRequest extends EventTarget {
    constructor() { super(); Object.defineProperty(this, STATE, { value: { headers: new Headers(), number: 0 }, writable: true }); this.readyState = 0; this.status = 0; this.statusText = ''; this.responseText = ''; this.responseURL = ''; this.responseType = ''; this.timeout = 0; this.withCredentials = false; this.upload = new EventTarget(); }
    open(method, url, isAsync = true) { if (!isAsync) throw new DOMException('Requests that make the page wait are not supported.', 'InvalidAccessError'); Object.assign(this[STATE], { method: String(method).toUpperCase(), url: resolve(url), headers: new Headers() }); this[STATE].number++; step(this, 1); }
    setRequestHeader(name, value) { this[STATE].headers.append(name, value); }
    overrideMimeType() { }
    getResponseHeader(name) { return this[STATE].answer ? this[STATE].answer.get(name) : null; }
    getAllResponseHeaders() { return this[STATE].answer ? [...this[STATE].answer].map(([name, value]) => `${name}: ${value}\r\n`).join('') : ''; }
    get response() { if (this.readyState !== 4) return null; if (this.responseType === 'json') { try { return JSON.parse(this.responseText); } catch { return null; } } return this.responseType === 'document' ? new DOMParser().parseFromString(this.responseText) : this.responseText; }
    abort() { this[STATE].number++; if (this.readyState > 0 && this.readyState < 4) { step(this, 4); fire(this, new ProgressEvent('abort')); fire(this, new ProgressEvent('loadend')); } this.readyState = 0; }
    send(body = null) {
      const state = this[STATE], number = state.number;
      if (this.timeout) setTimeout(() => { if (state.number === number && this.readyState < 4) { state.number++; step(this, 4); fire(this, new ProgressEvent('timeout')); fire(this, new ProgressEvent('loadend')); } }, this.timeout);
      $.request(state.method, state.url, [...state.headers].flat(), pack(body, state.headers), true, (status, words, url, headers, content) => {
        if (state.number !== number) return;
        state.answer = new Headers();
        for (let i = 0; i < headers.length; i += 2) state.answer.set(headers[i], headers[i + 1]);
        this.status = status; this.statusText = status ? words : ''; this.responseURL = url; this.responseText = content;
        if (status) { step(this, 2); step(this, 3); }
        step(this, 4);
        fire(this, new ProgressEvent(status ? 'load' : 'error', { loaded: content.length, total: content.length }));
        fire(this, new ProgressEvent('loadend'));
      });
    }
  }
  const step = (request, value) => { request.readyState = value; fire(request, new Event('readystatechange')); };
  define(XMLHttpRequest, { UNSENT: 0, OPENED: 1, HEADERS_RECEIVED: 2, LOADING: 3, DONE: 4 });
  define(XMLHttpRequest.prototype, { DONE: 4 });
  addHandlers(XMLHttpRequest.prototype);
  class AbortSignal extends EventTarget {
    constructor() { super(); this.aborted = false; this.reason = undefined; this.onabort = null; }
    throwIfAborted() { if (this.aborted) throw this.reason; }
    static timeout(milliseconds) { const control = new AbortController(); setTimeout(() => control.abort(new DOMException('It took too long.', 'TimeoutError')), milliseconds); return control.signal; }
  }
  class AbortController {
    constructor() { this.signal = new AbortSignal(); }
    abort(reason = new DOMException('It was aborted.', 'AbortError')) { const signal = this.signal; if (signal.aborted) return; signal.aborted = true; signal.reason = reason; const event = new Event('abort'); if (signal.onabort) run(() => signal.onabort(event)); fire(signal, event); }
  }

  // Timers and the rest.
  const code = action => typeof action === 'function' ? action : $.compile(text(action), '');
  const setTimeout = (action, delay, ...values) => $.startTimer(values.length ? () => code(action)(...values) : code(action), Number(delay) || 0, false);
  const setInterval = (action, delay, ...values) => $.startTimer(values.length ? () => code(action)(...values) : code(action), Number(delay) || 0, true);
  const clearTimeout = id => $.stopTimer(Number(id) || 0);
  const requestAnimationFrame = action => $.startTimer(() => action($.now()), 16, false);
  const queueMicrotask = action => { Promise.resolve().then(() => run(action)); };
  class DOMException extends Error { constructor(message = '', name = 'Error') { super(message); Object.defineProperty(this, 'name', { value: name }); this.code = 0; } }
  class Storage {
    getItem(key) { return $.getStored(this[STATE], text(key)); }
    setItem(key, value) { if (!$.store(this[STATE], text(key), text(value))) throw new DOMException('There is no more room.', 'QuotaExceededError'); }
    removeItem(key) { $.store(this[STATE], text(key), null); }
    clear() { for (const key of $.getStoredKeys(this[STATE])) this.removeItem(key); }
    key(index) { return $.getStoredKeys(this[STATE])[index] ?? null; }
    get length() { return $.getStoredKeys(this[STATE]).length; }
  }
  const createStorage = isLasting => new Proxy(Object.defineProperty(Object.create(Storage.prototype), STATE, { value: isLasting }), {
    get(target, name) { return typeof name === 'symbol' || name in Storage.prototype ? typeof target[name] === 'function' ? target[name].bind(target) : target[name] : target.getItem(name) ?? undefined; },
    set(target, name, value) { target.setItem(name, value); return true; },
    deleteProperty(target, name) { target.removeItem(name); return true; },
    has(target, name) { return name in Storage.prototype || target.getItem(name) !== null; },
    ownKeys() { return $.getStoredKeys(isLasting); },
    getOwnPropertyDescriptor(target, name) { const value = target.getItem(name); return value === null ? undefined : { value, enumerable: true, configurable: true, writable: true }; },
  });
  const matchMedia = query => ({ media: text(query), matches: $.matchesMedia(text(query)), onchange: null, addListener() { }, removeListener() { }, addEventListener() { }, removeEventListener() { }, dispatchEvent() { return true; } });
  const getComputedStyle = node => {
    const known = $.getStyle(node[ID]), own = node.style;
    const find = name => own.getPropertyValue(name) || known[name] || '';
    return new Proxy({}, { get(_, name) { return name === 'getPropertyValue' ? key => find(key) : typeof name === 'string' ? find(dashed(name)) : undefined; } });
  };
  const getSelection = () => ({ rangeCount: 0, isCollapsed: true, anchorNode: null, toString: () => '', removeAllRanges() { }, addRange() { }, getRangeAt: () => document.createRange() });
  class IntersectionObserver {
    constructor(action) { this.action = action; this.root = null; this.rootMargin = '0px'; this.thresholds = [0]; }
    // Everything counts as seen. So pictures that wait for that are loaded, and nothing stays invisible.
    observe(target) { setTimeout(() => { const room = target.getBoundingClientRect(); this.action([{ target, isIntersecting: true, intersectionRatio: 1, boundingClientRect: room, intersectionRect: room, rootBounds: null, time: $.now() }], this); }, 0); }
    unobserve() { }
    disconnect() { }
    takeRecords() { return []; }
  }
  class ResizeObserver {
    constructor(action) { this.action = action; }
    observe(target) { setTimeout(() => { const contentRect = target.getBoundingClientRect(); this.action([{ target, contentRect, borderBoxSize: [{ inlineSize: contentRect.width, blockSize: contentRect.height }], contentBoxSize: [{ inlineSize: contentRect.width, blockSize: contentRect.height }] }], this); }, 0); }
    unobserve() { }
    disconnect() { }
  }
  class TextEncoder {
    get encoding() { return 'utf-8'; }
    encode(value = '') { return Uint8Array.from($.toBytes(text(value))); }
  }
  class TextDecoder {
    get encoding() { return 'utf-8'; }
    decode(value) { return value ? $.fromBytes(Array.from(ArrayBuffer.isView(value) ? new Uint8Array(value.buffer, value.byteOffset, value.byteLength) : new Uint8Array(value))) : ''; }
  }
  const CSS = { escape: value => text(value).replace(/[^a-zA-Z0-9_\u0080-\uffff-]/g, '\\$&'), supports: () => false };
  const customElements = {
    define(name, Type) { if (custom.has(name)) throw new DOMException(`${name} is defined already.`, 'NotSupportedError'); custom.set(name, Type); for (const node of [...document.querySelectorAll(name)]) upgrade(node, Type); (waiting.get(name) || []).forEach(done => done(Type)); },
    get(name) { return custom.get(name); },
    whenDefined(name) { return custom.has(name) ? Promise.resolve(custom.get(name)) : new Promise(done => { waiting.set(name, [...waiting.get(name) || [], done]); }); },
    upgrade() { },
  };
  const waiting = new Map();
  const navigator = define({}, {
    userAgent: $.agent(), appName: 'Netscape', appVersion: '5.0', platform: 'TheSailOS', product: 'Gecko', vendor: '', language: $.languages()[0], languages: Object.freeze($.languages()),
    onLine: true, cookieEnabled: $.hasCookies(), hardwareConcurrency: 1, maxTouchPoints: 0, doNotTrack: '1', webdriver: false, plugins: [], mimeTypes: [], sendBeacon: () => true, javaEnabled: () => false,
  });
  const start = $.now();
  const performance = { now: () => $.now() - start, timeOrigin: Date.now(), timing: { navigationStart: Date.now() }, mark() { }, measure() { }, clearMarks() { }, clearMeasures() { }, getEntriesByType: () => [], getEntriesByName: () => [], getEntries: () => [] };
  const show = values => values.map(value => { try { return typeof value === 'string' ? value : value instanceof Error ? String(value.stack || value) : typeof value === 'object' && !(value instanceof Node) ? JSON.stringify(value) : String(value); } catch { return String(value); } }).join(' ');
  const console = {};
  for (const name of ['log', 'info', 'warn', 'error', 'debug', 'trace', 'dir', 'table']) console[name] = (...values) => $.log(name, show(values));
  for (const name of ['group', 'groupCollapsed', 'groupEnd', 'time', 'timeEnd', 'timeLog', 'count', 'clear', 'assert']) console[name] = () => { };
  const crypto = {
    getRandomValues(array) { const bytes = $.random(array.byteLength), target = new Uint8Array(array.buffer, array.byteOffset, array.byteLength); for (let i = 0; i < bytes.length; i++) target[i] = bytes[i]; return array; },
    randomUUID() { return $.newUuid(); },
  };

  // A length nobody can have needs no memory to say so.
  for (const name of ['Int8Array', 'Uint8Array', 'Uint8ClampedArray', 'Int16Array', 'Uint16Array', 'Int32Array', 'Uint32Array', 'Float32Array', 'Float64Array', 'ArrayBuffer']) {
    const Native = window[name], most = 16000000;
    const check = size => { if (typeof size === 'number' && size * (Native.BYTES_PER_ELEMENT || 1) > most) throw new RangeError('Invalid array length'); };
    window[name] = new Proxy(Native, { construct(target, values, Type) { check(values[0]); return Reflect.construct(target, values, Type); } });
    Native.prototype.constructor = window[name];
  }

  // The engine makes no scripts of texts itself; the host checks them first.
  const NativeFunction = window.Function;
  const createFunction = values => { const all = values.map(text); return $.compile(all.pop() || '', all.join(',')); };
  window.Function = new Proxy(NativeFunction, { apply: (_, self, values) => createFunction(values), construct: (_, values) => createFunction(values) });
  Object.defineProperty(NativeFunction.prototype, 'constructor', { value: window.Function, writable: true, configurable: true });
  window.eval = value => typeof value === 'string' ? $.evaluate(value) : value;

  class CSSStyleSheet {
    constructor() { Object.defineProperty(this, STATE, { value: { rules: [], homes: [] } }); }
    get cssRules() { return this[STATE].rules.map(cssText => ({ cssText })); }
    insertRule(rule, index = 0) { this[STATE].rules.splice(index, 0, text(rule)); refreshSheet(this); return index; }
    deleteRule(index) { this[STATE].rules.splice(index, 1); refreshSheet(this); }
    replaceSync(value) { this[STATE].rules = [text(value)]; refreshSheet(this); }
    replace(value) { this.replaceSync(value); return Promise.resolve(this); }
  }
  const refreshSheet = sheet => { for (const node of sheet[STATE].homes) node.textContent = sheet[STATE].rules.join('\n'); };
  let adopted = [];
  Object.defineProperty(Document.prototype, 'adoptedStyleSheets', {
    configurable: true,
    get() { return adopted.slice(); },
    set(sheets) {
      for (const sheet of adopted) for (const node of sheet[STATE].homes.splice(0)) node.remove();
      adopted = [...sheets];
      for (const sheet of adopted) { const node = document.createElement('style'); document.head.append(node); sheet[STATE].homes.push(node); refreshSheet(sheet); }
    },
  });

  addHandlers(HTMLElement.prototype);
  addHandlers(Document.prototype);
  addHandlers(window);
  for (const name of 'SVGAnimatedString DocumentType CSSStyleDeclaration CSSRule StyleSheet DataTransfer File FileList FileReader Range Selection TreeWalker NodeIterator Window Navigator History Location Screen Performance PerformanceObserver PerformanceEntry ProcessingInstruction Attr NamedNodeMap HTMLOptionsCollection HTMLFormControlsCollection HTMLMediaElement SVGGraphicsElement DOMRect DOMRectReadOnly DOMPoint DOMMatrix ImageData CanvasRenderingContext2D MediaQueryList ValidityState Crypto'.split(' ')) {
    // Only names, so that a script can ask whether something is one of them.
    Object.defineProperty(window, name, { value: named(name, class { observe() { } disconnect() { } }), writable: true, configurable: true, enumerable: false });
  }
  window.PerformanceObserver.supportedEntryTypes = [];
  for (const name of 'TouchEvent ClipboardEvent WheelEvent DragEvent AnimationEvent TransitionEvent CompositionEvent BeforeUnloadEvent PageTransitionEvent PromiseRejectionEvent CloseEvent SecurityPolicyViolationEvent'.split(' ')) {
    Object.defineProperty(window, name, { value: named(name, class extends UIEvent { }), writable: true, configurable: true, enumerable: false });
  }
  const globals = {
    CSSStyleSheet, window, self: window, top: window, parent: window, frames: window, document, location, history, navigator, performance, console, crypto, customElements, CSS, screen: undefined,
    EventTarget, Event, UIEvent, CustomEvent, MouseEvent, PointerEvent, KeyboardEvent, InputEvent, FocusEvent, SubmitEvent, ErrorEvent, PopStateEvent, HashChangeEvent, MessageEvent, StorageEvent, ProgressEvent,
    Node, NodeList, HTMLCollection, CharacterData, Text, Comment, Element, HTMLElement, SVGElement, DocumentFragment, ShadowRoot: DocumentFragment, Document, HTMLDocument, DOMParser, XMLSerializer, DOMTokenList, DOMException, Image: class { constructor(width, height) { const node = document.createElement('img'); if (width) node.width = width; if (height) node.height = height; return node; } },
    Option: class { constructor(label = '', value, _, isChosen) { const node = document.createElement('option'); node.textContent = label; if (value !== undefined) node.value = value; if (isChosen) node.selected = true; return node; } },
    MutationObserver, IntersectionObserver, ResizeObserver, URL, URLSearchParams, Headers, FormData, Blob, Response, Request, fetch, XMLHttpRequest, AbortController, AbortSignal, Storage, TextEncoder, TextDecoder,
    setTimeout, setInterval, clearTimeout, clearInterval: clearTimeout, requestAnimationFrame, cancelAnimationFrame: clearTimeout, requestIdleCallback: action => setTimeout(() => action({ didTimeout: false, timeRemaining: () => 10 }), 1), cancelIdleCallback: clearTimeout, setImmediate: action => setTimeout(action, 0), queueMicrotask,
    localStorage: createStorage(true), sessionStorage: createStorage(false), matchMedia, getComputedStyle, getSelection, NodeFilter: { SHOW_ALL: -1, SHOW_ELEMENT: 1, SHOW_TEXT: 4, SHOW_COMMENT: 128, FILTER_ACCEPT: 1, FILTER_REJECT: 2, FILTER_SKIP: 3 },
    alert: (message = '') => { $.ask('alert', text(message), ''); }, confirm: (message = '') => $.ask('confirm', text(message), '') !== null, prompt: (message = '', value = '') => $.ask('prompt', text(message), text(value)),
    open: link => { if (link) $.open(resolve(link)); return null; }, close() { }, stop() { }, print() { }, focus() { }, blur() { }, postMessage(data) { setTimeout(() => fire(window, new MessageEvent('message', { data, origin: location.origin, source: window })), 0); },
    scrollTo: (x, y) => $.scroll(0, typeof x === 'object' ? Number(x.top) || 0 : Number(y) || 0), scroll: (x, y) => window.scrollTo(x, y), scrollBy: (x, y) => $.scroll(0, $.view()[0] + (typeof x === 'object' ? Number(x.top) || 0 : Number(y) || 0)),
    atob: value => { const result = $.fromBase64(text(value)); if (result === null) throw new DOMException('This is not base64.', 'InvalidCharacterError'); return result; }, btoa: value => { const result = $.toBase64(text(value)); if (result === null) throw new DOMException('There are letters that do not fit.', 'InvalidCharacterError'); return result; },
    structuredClone: value => value === undefined ? undefined : JSON.parse(JSON.stringify(value)), reportError: report, name: '', closed: false, opener: null, length: 0, isSecureContext: location.protocol === 'https:', origin: location.origin, devicePixelRatio: 1, screenX: 0, screenY: 0,
    addEventListener: EventTarget.prototype.addEventListener, removeEventListener: EventTarget.prototype.removeEventListener, dispatchEvent: EventTarget.prototype.dispatchEvent,
  };
  for (const name of Object.keys(globals)) {
    // Functions of the window know their window, however they are called.
    const value = globals[name], isMethod = /EventListener$|^dispatchEvent$/.test(name);
    Object.defineProperty(window, name, { value: isMethod ? value.bind(window) : value, writable: true, configurable: true, enumerable: false });
  }
  for (const [name, index] of [['innerWidth', 1], ['outerWidth', 1], ['innerHeight', 2], ['outerHeight', 2], ['scrollY', 0], ['pageYOffset', 0]]) Object.defineProperty(window, name, { get: () => $.view()[index], set() { }, configurable: true });
  for (const name of ['scrollX', 'pageXOffset']) Object.defineProperty(window, name, { get: () => 0, configurable: true });
  Object.defineProperty(window, 'screen', { get: () => { const [, width, height] = $.view(); return { width, height, availWidth: width, availHeight: height, colorDepth: 24, pixelDepth: 24, orientation: { type: 'landscape-primary', angle: 0 } }; }, configurable: true });
  Object.defineProperty(window, 'location', { get: () => location, set: value => { location.href = value; }, configurable: true });
  Object.defineProperty(window, 'event', { value: undefined, writable: true, configurable: true });
  delete window.BigInt;

  // What the browser itself says to the page.
  const makers = { click: PointerEvent, dblclick: MouseEvent, contextmenu: MouseEvent, input: InputEvent, submit: SubmitEvent, focus: FocusEvent, blur: FocusEvent, focusin: FocusEvent, focusout: FocusEvent, popstate: PopStateEvent, hashchange: HashChangeEvent };
  return {
    fire(id, type, bubbles, cancelable, details, submitter) {
      const target = id ? wrap(id) : window;
      const Type = makers[type] || (type.startsWith('mouse') ? MouseEvent : type.startsWith('pointer') ? PointerEvent : type.startsWith('key') ? KeyboardEvent : Event);
      const values = details ? JSON.parse(details) : {};
      if (submitter) values.submitter = wrap(submitter);
      if (type === 'popstate') { historyState = values.state === null || values.state === undefined ? null : JSON.parse(values.state); values.state = historyState; }
      const event = new Type(type, { ...values, bubbles, cancelable });
      event[STATE].trusted = true;
      window.event = event;
      const isAllowed = fire(target, event);
      window.event = undefined;
      return isAllowed;
    },
    runTimer(action) { run(action); },
  };
})
