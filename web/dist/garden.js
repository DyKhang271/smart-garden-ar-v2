const $ = selector => document.querySelector(selector)
const root = document.documentElement
const header = $('header')
const menu = $('#menu')
const links = Array.from(document.querySelectorAll('nav a'))
const sections = links.map(link => $(link.hash))
const hero = $('.hero')
const motion = $('#motion')
const reduced = matchMedia('(prefers-reduced-motion: reduce)')
const countButton = $('#try')
const result = $('#result')
const dots = [...document.querySelectorAll('.marks i')]
let timer

function setMenu(open) {
  if (open === header.classList.contains('open')) return
  header.classList.toggle('open', open)
  menu.setAttribute('aria-expanded', open)
}
menu.onclick = () => setMenu(!header.classList.contains('open'))
document.addEventListener('click', event => {
  if (!menu.contains(event.target)) setMenu(false)
})
document.addEventListener('keydown', event => {
  if (event.key === 'Escape' && header.classList.contains('open')) {
    setMenu(false)
    menu.focus()
  }
})
header.addEventListener('focusout', event => {
  if (!header.contains(event.relatedTarget)) setMenu(false)
})

let sectionTops, pageEnd, current = 0
function followPage() {
  const y = window.scrollY
  revealPage(y)
  const active = y >= pageEnd ? links.length-1 : sectionTops.findLastIndex(top => y >= top)
  header.classList.toggle('solid',y > 36)
  if (active !== current && active >= 0) {
    links[current].removeAttribute('aria-current')
    links[active].setAttribute('aria-current','location')
    current = active
  }
}
function measurePage() {
  sectionTops = sections.map(section => section.getBoundingClientRect().top + scrollY - innerHeight*.32)
  pageEnd = root.scrollHeight - innerHeight - 3
  measureReveals()
  followPage()
}
window.addEventListener('scroll', followPage, {passive:true})
window.addEventListener('resize', () => {
  if (innerWidth > 960) setMenu(false)
  measurePage()
})

// The illustration uses fixed fruit positions. No camera or uploaded photo.
for (const dot of dots) dot.style.setProperty('--delay', (0.23 + parseFloat(dot.style.getPropertyValue('--y')) * .014) + 's')
function showTotal() {
  result.textContent = dots.length + ' quả trong ảnh'
}
countButton.onclick = () => {
  const on = hero.classList.toggle('counting')
  countButton.setAttribute('aria-pressed', on)
  $('#try span').textContent = on ? 'Xem cảm biến' : 'Thử đếm quả'
  clearTimeout(timer)
  result.textContent = ''
  if (on) {
    if ($('#cluster').getBoundingClientRect().bottom > innerHeight) $('#cluster').scrollIntoView({block:'nearest'})
    if (root.classList.contains('still')) showTotal()
    else timer = setTimeout(showTotal, 1650)
  }
}

const layers = [[$('.house'),-6],[$('.scene'),9],[$('.leaves'),-19]]
let parallax
function move(x,y) {
  cancelAnimationFrame(parallax)
  parallax = requestAnimationFrame(() => {
    for (const [layer,factor] of layers) {
      layer.style.transform = 'translate3d('+x*factor+'px,'+y*factor+'px,0)'
    }
  })
}
new IntersectionObserver(([entry]) => {
  hero.classList.toggle('offstage', !entry.isIntersecting)
}).observe(hero)
if (!reduced.matches) {
  hero.classList.add('intro-motion')
  $('.house').onanimationend = () => hero.classList.remove('intro-motion')
}
hero.onpointermove = e => {
  if (e.pointerType === 'mouse' && !root.classList.contains('still')) {
    move(2*e.clientX/innerWidth-1,2*e.clientY/innerHeight-1)
  }
}
hero.onpointerleave = () => move(0,0)
function setStill(still) {
  root.classList.toggle('still', still)
  motion.title = still ? 'Bật hiệu ứng' : 'Tạm dừng hiệu ứng'
  motion.setAttribute('aria-label',motion.title)
  $('#motion use').setAttribute('href',still ? '#play' : '#pause')
  if (still) {
    hero.classList.remove('intro-motion')
    move(0,0)
    clearTimeout(timer)
    if (hero.classList.contains('counting')) showTotal()
  }
  revealPage(scrollY)
}
motion.onclick = () => setStill(!root.classList.contains('still'))
reduced.onchange = () => setStill(reduced.matches)

const tour = $('#ung-dung')
const rail = $('.screens')
const screens = [...tour.querySelectorAll('.screen')]
const viewport = $('.viewport')
const viewer = $('dialog')
const lightbox = $('.lightbox')
const preview = $('#app-preview')
const captions = $('.captions')
const images = [...viewport.querySelectorAll('img:not(.dock)')]
const decoded = images.map(img => img.decode().then(() => true, () => false))
let screenIndex = 0
let requested = 0

function position(page, offset) {
  tour.style.setProperty('--page', -100 * page + '%')
  tour.style.setProperty('--offset', offset)
}
function nextIndex(index) {
  return (index + screens.length) % screens.length
}
function renderScreen(index) {
  screenIndex = requested = index
  position(index ? 1 : 0, index === 2 ? 1 : 0)
  tour.style.setProperty('--part', index * 100 + '%')
  screens.forEach((button,i) => {
    button.setAttribute('aria-pressed',i === index)
    captions.children[i].classList.toggle('selected', i === index)
  })
  rail.style.setProperty('--badge',screens[index].style.getPropertyValue('--seen') || 1)
  const title = screens[index].querySelector('.title').textContent
  $('.counter').textContent = (index+1) + ' / ' + screens.length
  $('.device').setAttribute('aria-label','Phóng to màn hình ' + title)
  $('.sr-only').textContent = title + '. ' + captions.children[index].textContent
  $('#gallery-title').textContent = title
}
async function showScreen(index) {
  const next = requested = nextIndex(index)
  if (!images[next].complete) {
    $('.counter').textContent = 'Đang tải…'
    $('.sr-only').textContent = $('#gallery-title').textContent = 'Đang tải màn hình'
  }
  const ready = await decoded[next]
  if (requested !== next) return
  if (!ready) {
    renderScreen(screenIndex)
    $('.counter').textContent = $('.sr-only').textContent = 'Không tải được ảnh'
    return
  }
  renderScreen(next)
}

screens.forEach((button,i) => {
  const caption = document.createElement('span')
  caption.textContent = button.querySelector('.desc').textContent
  captions.append(caption)
  button.onclick = () => showScreen(i)
})
renderScreen(0)
tour.addEventListener('click', event => {
  const arrow = event.target.closest('[data-step]')
  if (arrow) showScreen(requested + Number(arrow.dataset.step))
})
tour.onkeydown = event => {
  if (event.altKey || event.metaKey || event.ctrlKey) return
  const targets = {ArrowLeft:requested-1, ArrowRight:requested+1, Home:0, End:screens.length-1}
  if (!Object.hasOwn(targets,event.key)) return
  event.preventDefault()
  const index = nextIndex(targets[event.key])
  if (event.target.closest('.screen')) screens[index].focus({preventScroll:true})
  showScreen(index)
}
let zoom
function zoomScreen(closing) {
  if (root.classList.contains('still')) return
  const large = lightbox.querySelector('.viewport')
  const from = viewport.getBoundingClientRect()
  const to = large.getBoundingClientRect()
  const x = from.left - to.left + (from.width-to.width)/2
  const y = from.top - to.top + (from.height-to.height)/2
  const small = 'translate('+x+'px,'+y+'px) scale('+from.width/to.width+')'
  return large.animate([{transform:small},{transform:'none'}],{
    duration:closing ? 245 : 390,
    direction:closing ? 'reverse' : 'normal',
    easing:closing ? 'ease-in-out' : 'cubic-bezier(.2,.82,.25,1)'
  })
}
$('.device').onclick = () => {
  if (!lightbox.querySelector('.viewport')) lightbox.append(viewport.cloneNode(true),$('.pager').cloneNode(true))
  if (root.clientWidth < innerWidth) root.style.scrollbarGutter = 'stable'
  viewer.showModal()
  zoom = zoomScreen(false)
}
async function closeViewer() {
  if (viewer.classList.contains('closing')) return
  viewer.classList.add('closing')
  if (zoom?.playState === 'running') zoom.reverse()
  else zoom = zoomScreen(true)
  if (zoom) await zoom.finished
  viewer.close()
  viewer.classList.remove('closing')
}
$('.close').onclick = closeViewer
viewer.oncancel = event => {
  event.preventDefault()
  closeViewer()
}
viewer.onclick = event => {
  if (event.target === viewer) closeViewer()
}

// Track the finger only after horizontal intent. Keep page scroll and pinch zoom native.
for (const surface of [preview,lightbox]) {
  let swipe, blockTap
  surface.addEventListener('click', e => {
    if (blockTap && e.detail) {
      e.preventDefault()
      e.stopPropagation()
    }
  },true)
  surface.onpointerdown = e => {
    blockTap = false
    if (!e.isPrimary || e.button || e.target.closest('.pager,.close')) return
    swipe = {id:e.pointerId, x:e.clientX, y:e.clientY, time:e.timeStamp}
  }
  surface.onpointermove = e => {
    if (swipe?.id !== e.pointerId) return
    const dx = swipe.x-e.clientX
    if (!swipe.width) {
      if (Math.abs(dx) < 7) return
      if (Math.abs(dx) < Math.abs(swipe.y-e.clientY)) {
        swipe = null
        return
      }
      const view = surface.querySelector('.viewport')
      const track = new DOMMatrixReadOnly(getComputedStyle(view.querySelector('.track')).transform)
      const sheet = view.querySelector('.sheet')
      swipe.width = view.clientWidth
      swipe.page = -track.m41/swipe.width
      swipe.offset = -new DOMMatrixReadOnly(getComputedStyle(sheet).transform).m42 / sheet.lastElementChild.offsetTop
      requested = screenIndex
      surface.setPointerCapture(e.pointerId)
      tour.classList.add('dragging')
    }
    swipe.delta = dx
    const next = nextIndex(screenIndex+Math.sign(dx))
    if (root.classList.contains('still') || !images[next].naturalWidth) return
    const t = Math.min(1, Math.abs(dx)/swipe.width)
    position(swipe.page + (Number(next > 0)-swipe.page)*t, swipe.offset + (Number(next === 2)-swipe.offset)*t)
  }
  function release(e) {
    if (swipe?.id !== e.pointerId) return
    blockTap = !!swipe.width || Math.abs(swipe.x-e.clientX) >= 7
    const {width,delta,time} = swipe
    swipe = null
    if (!width) return
    tour.classList.remove('dragging')
    const flip = e.type === 'pointerup' && Math.abs(delta) > Math.min(width*.26, (e.timeStamp-time < 240 ? 22 : 70))
    showScreen(screenIndex + (flip ? Math.sign(delta) : 0))
  }
  surface.onpointerup = surface.onpointercancel = release
  surface.onlostpointercapture = e => {
    if (e.target === surface) release(e)
  }
}

const turntable = $('.turntable')
const model = $('.model')
const hint = $('.hint span')
const spin = new Image()
let frame = 0, target = 0, drag, rotation
let manualAngle = false

// Only the crop moves. All 48 angles share one decoded texture.
function renderAngle(angle) {
  const next = (Math.round(angle) % 48 + 48) % 48
  if (next === frame) return
  frame = next
  spin.style.transform = 'translate3d(' + -(frame%8)*12.5 + '%, ' + -Math.floor(frame/8)*100/6 + '%, 0)'
}
function rotateBy(frames) {
  manualAngle = true
  cancelAnimationFrame(rotation)
  const origin = frame
  target = (target + frames + 48) % 48
  const delta = (target-origin+72)%48-24
  const start = performance.now()
  function step(now) {
    const t = root.classList.contains('still') ? 1 : Math.min(1,(now-start)/Math.max(1,Math.abs(delta)*32))
    renderAngle(origin + delta * (1-Math.pow(1-t,1.25)))
    if (t < 1) rotation = requestAnimationFrame(step)
  }
  step(start)
}
const near = new IntersectionObserver(async ([entry]) => {
  if (!entry.isIntersecting) return
  near.disconnect()
  hint.textContent = 'Đang tải các góc xoay…'
  spin.alt = ''
  spin.className = 'atlas'
  spin.src = 'media/spin.webp'
  try {
    await spin.decode()
  } catch {
    hint.textContent = 'Chưa tải được các góc xoay'
    turntable.querySelectorAll('button').forEach(b => b.disabled = true)
    return
  }
  model.append(spin)
  turntable.classList.add('ready')
  hint.textContent = 'Kéo để xoay 360°'
}, {rootMargin:'450px'})
near.observe(turntable)
turntable.onpointerdown = event => {
  if (!event.isPrimary || event.button || event.target.closest('button')) return
  manualAngle = true
  cancelAnimationFrame(rotation)
  target = frame
  turntable.setPointerCapture(event.pointerId)
  drag = {x:event.clientX,angle:frame,width:turntable.clientWidth}
}
turntable.onpointermove = event => {
  if (drag && turntable.hasPointerCapture(event.pointerId)) {
    renderAngle(drag.angle + (event.clientX-drag.x)*48/drag.width)
    target = frame
  }
}
turntable.onlostpointercapture = () => drag = null
turntable.querySelectorAll('button').forEach((button,i) => {
  button.onclick = () => rotateBy(i ? 6 : -6)
})
turntable.onkeydown = event => {
  if (event.key === 'ArrowLeft' || event.key === 'ArrowRight') {
    event.preventDefault()
    rotateBy(event.key === 'ArrowLeft' ? -6 : 6)
  }
}

const choices = document.querySelectorAll('.choices button')
const water = $('#water')
const pump = $('#pump')
function updateKit(n) {
  choices.forEach(button => button.setAttribute('aria-pressed',button.value === n))
  $('.choices').style.setProperty('--shift',(n-1)*100+'%')
  $('.pots').dataset.n = n
  $('#count').textContent = n + ' chậu'
  $('#soil').textContent = n + ' đầu đo độ ẩm đất và ' + n + ' mã AR'
  pump.previousElementSibling.setAttribute('aria-hidden',water.checked)
  pump.setAttribute('aria-hidden',!water.checked)
  pump.textContent = n + ' ngõ ra tưới, mỗi chậu một ngõ'
}
choices.forEach(button => button.onclick = () => updateKit(button.value))
water.onchange = () => updateKit($('.choices [aria-pressed=true]').value)
updateKit('1')

// Measure layout without the visual transforms. Scrolling only updates progress.
const narrow = matchMedia('(max-width:780px)')
const reveals = Array.from(document.querySelectorAll(
  '.app-heading > *, .screens, .screen, #app-preview, .device, .captions, ' +
  '.ar-copy > *, .turntable, .config > *, .kit-list, .faq h2, .faq details'
), el => ({el}))

function measureReveals() {
  const height = innerHeight
  for (const item of reveals) {
    const {el} = item
    const step = el.classList.contains('screen')
    item.skip = !el.offsetHeight || (el === rail && !narrow.matches) || (step && narrow.matches)
    let top = 0
    for (let node=el;node;node=node.offsetParent) top += node.offsetTop
    const travel = el === turntable || el.classList.contains('device')
      ? Math.min(height*.58, el.offsetHeight)
      : Math.min(height*.21, Math.max(112, el.offsetHeight*.95))
    item.start = top-height
    item.end = Math.min(item.start+travel, pageEnd)
    item.last = -1
  }
}

function revealPage(y) {
  const still = root.classList.contains('still')
  for (const item of reveals) {
    const {el,start,end} = item
    const t = still || item.skip || y >= end ? 1 : Math.max(0,(y-start)/(end-start))
    if (item.last === t) continue
    item.last = t
    const progress = t*t*(3-2*t)
    el.classList.toggle('entering',t < 1)
    el.style.setProperty('--seen',progress)
    if (el === screens[screenIndex]) rail.style.setProperty('--badge',progress)
    if (el === screens[1]) rail.style.setProperty('--middle',progress)
    if (el === screens[2]) rail.style.setProperty('--last',progress)
    if (el === turntable && !manualAngle) {
      renderAngle(-12*(1-progress))
      target = frame
    }
  }
}

new ResizeObserver(measurePage).observe(document.body)
measurePage()
setStill(reduced.matches)
