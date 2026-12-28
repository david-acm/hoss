// The landing page's name field (Pages/Home.razor), as a name is submitted: Done on a phone's keyboard, Enter, or simply
// leaving the field. The page then greets the name in the field's place (Blazor marks the block `greeted`), and a name that
// was just typed slides from the field into its place in that line (the owner's pick), so it is seen to become the welcome.
//
// The slide (FLIP, as the code field's move in hoss-code-field.js): once the line stands, where the name was typed is
// measured from where it now is (--name-from-x, -y, and -scale for the two text sizes) and the CSS animation plays from
// there (`data-name-motion="in"` on the block; Home.razor.css). With prefers-reduced-motion the CSS fades it instead.
// A name that did not change brings the line back as it was, with no show. The way back to the field has no slide either:
// a phone draws its cursor in the wrong place in a field that is moving.
//
// A known name wiped by mistake comes back as the field is left, before anything else hears of it: a tap on a way in then
// goes in under that name. The field of a player with no name yet stays as it is.
//
// A tap on the field stays here: MudBlazor would hear it on the server and answer by giving the field the focus it already
// has, and on a slow line that answer comes after Done and brings the keyboard back up.

/** Minds the name field on `landing`; returns what lets go of it. */
export function watchName(landing) {
  const block = landing.querySelector('.name-block');
  if (!block) return () => {};

  const greeted = () => block.classList.contains('greeted');
  let was = greeted();
  let before = '';       // the name as the field took the focus
  let changed = false;   // whether it was another as the field was left

  const still = () => {
    delete block.dataset.nameMotion;
    for (const p of ['--name-from-x', '--name-from-y', '--name-from-scale']) block.style.removeProperty(p);
  };

  const slide = () => {
    const field = block.querySelector('#name'), name = block.querySelector('.greeting-name');
    if (!field || !name) return;
    const to = name.getBoundingClientRect(), from = field.getBoundingClientRect();
    // A tablet draws the page larger (CSS zoom), and browsers differ on which pixels a box is measured in: ask.
    name.style.transform = 'translateX(100px)';
    const unit = (name.getBoundingClientRect().left - to.left) / 100 || 1;
    name.style.transform = '';
    const typed = getComputedStyle(field), said = getComputedStyle(name);
    const px = value => `${+value.toFixed(2)}px`;
    block.style.setProperty('--name-from-x', px((from.left - to.left) / unit + parseFloat(typed.paddingLeft)));
    block.style.setProperty('--name-from-y', px((from.top + from.height / 2 - to.top - to.height / 2) / unit));
    block.style.setProperty('--name-from-scale', `${+(parseFloat(typed.fontSize) / parseFloat(said.fontSize)).toFixed(3)}`);
    block.dataset.nameMotion = 'in';
    Promise.allSettled(block.getAnimations({ subtree: true }).map(a => a.finished)).then(still);
  };

  const taken = () => {
    before = block.querySelector('#name').value;
    changed = false;   // back before the server answered: its line must not slide over what is being typed
    still();
  };

  const left = () => {
    const field = block.querySelector('#name');
    if (!field.value.trim() && before.trim()) {
      field.value = before;
      field.dispatchEvent(new Event('input', { bubbles: true }));
    }
    changed = field.value.trim() !== before.trim();
  };

  const pressed = e => {
    if (e.key === 'Enter' && !e.isComposing) block.querySelector('#name').blur();
  };

  const tapped = e => e.stopPropagation();

  const observer = new MutationObserver(() => {
    const now = greeted();
    if (now === was) return;
    was = now;
    if (now && changed) slide();
    changed = false;
  });
  observer.observe(block, { attributes: true, attributeFilter: ['class'] });
  block.addEventListener('focusin', taken);
  block.addEventListener('focusout', left);
  block.addEventListener('keydown', pressed);
  block.addEventListener('click', tapped);

  return () => {
    observer.disconnect();
    block.removeEventListener('focusin', taken);
    block.removeEventListener('focusout', left);
    block.removeEventListener('keydown', pressed);
    block.removeEventListener('click', tapped);
    still();
  };
}
