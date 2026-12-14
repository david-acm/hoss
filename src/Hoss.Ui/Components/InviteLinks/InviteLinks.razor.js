// The lobby's INVITE and COPY LINK act here, inside the tap: navigator.share and the clipboard need the user's
// gesture, which a round trip to the server would lose. Components/InviteLinks renders the buttons.

export function canShare() {
  return typeof navigator.share === 'function';
}

// share: whether INVITE is the browser's (false in the app, where the host's share sheet answers the tap in .NET).
export function wire(root, link, title, share, dotnet) {
  root.addEventListener('click', event => {
    const button = event.target.closest('[data-action]');
    if (!button) {
      return;
    }
    if (button.dataset.action === 'share' && share) {
      navigator.share({ title, url: link }).catch(() => { /* cancelled, or refused: nothing to do */ });
    } else if (button.dataset.action === 'copy') {
      copy(link).then(done => done && dotnet.invokeMethodAsync('Copied'));
    }
  });
}

function copy(text) {
  if (navigator.clipboard && window.isSecureContext) {
    return navigator.clipboard.writeText(text).then(() => true, () => fallback(text));
  }
  return Promise.resolve(fallback(text));
}

// Without the async clipboard (an insecure context, an older web view): a hidden field and the old copy command.
function fallback(text) {
  const field = document.createElement('textarea');
  field.value = text;
  field.setAttribute('readonly', '');
  field.style.position = 'fixed';
  field.style.opacity = '0';
  document.body.appendChild(field);
  field.select();
  let done = false;
  try {
    done = document.execCommand('copy');
  } catch {
    done = false;
  }
  field.remove();
  return done;
}
