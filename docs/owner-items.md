# Brief: the Hoss owner items, on the owner's Mac

You're an agent on the owner's Mac mini with a terminal and a browser (GitHub, App Store Connect, Azure portal).
Your job: do every setup step for the GitHub repo `david-acm/hoss` that needs the owner's accounts, using the
script `infra/scripts/hoss-owner.sh`. Bring each step to the exact screen where a person must act, hand it to the owner, then
run the script and check the result.

## Ground rules

- **Never see, print, paste or store a secret:** not the `.p8` key, not the feedback inbox key, not a token. The
  script reads secrets from files and never prints them. Never `cat` a key, never pass one on a command line.
- **The owner, not you, does:** signing in (GitHub, Apple, Azure, MFA), approving a device code, generating or
  downloading a key, accepting terms or payment, typing the privacy facts (their legal details), and approving
  deployments or merging PRs.
- **Stop at every `HUMAN:` line the script prints:** if it's followed by a `BROWSER:` line, open that page
  first, then tell the owner exactly what to do there and wait until they say "done".
- **Don't change anything the steps below don't name.** If something doesn't match this brief, stop and ask.
- **Destructive questions (delete a branch, discard changes, open the PR) are the owner's to answer.** Ask, don't
  answer them yourself. `HOSS_YES=1` only answers the ordinary "Run this step?" questions.

## Setup (once)

1. Get the script: `git clone https://github.com/david-acm/hoss ~/hoss` (or `git -C ~/hoss pull` if it's
   there), then `cd ~/hoss`; every command below runs from there. The script (`infra/scripts/hoss-owner.sh`) installs missing tools with Homebrew
   (asking first), signs in to GitHub and Azure when needed, and keeps its own copy of the repo in
   `~/.cache/hoss-owner/hoss` for the steps that need repo files.
2. Run `bash infra/scripts/hoss-owner.sh status`. If it asks to sign in to GitHub:
   - open https://github.com/login/device in the browser;
   - tell the owner: "Enter the code the terminal shows, then approve as david-acm."
3. Paste the status output to the owner. Do the steps marked "to do", in the order below.

## Steps

### 1. `release-key`: the App Store Connect key where the release job uploads
Since PR #155 one macOS job checks, signs and uploads each release, in the `ios-signing` environment, with no
approval step. That job and the Linux processing check (`testflight-status`) both need the key file
`AuthKey_<KEYID>.p8` (the Key ID is in the repo variable `ASC_KEY_ID`; today `2Y3PY6KS32`). The script looks in
`~/Downloads`, `~/private_keys`, `~/.private_keys`, `~/.appstoreconnect/private_keys`.
- Run `HOSS_YES=1 bash infra/scripts/hoss-owner.sh release-key`.
- **If it finds the file:** it sets `ASC_API_KEY_P8` in `ios-signing` and in `testflight-status` (creating that one,
  main only, no reviewer). Done.
- **If it doesn't (exit code 2):** ask the owner whether they have that `.p8` somewhere (a password manager,
  another folder). If they do, ask them to put it in `~/Downloads`, then run the same command again.
- **If they don't have it, a new key is needed:**
  1. Open https://appstoreconnect.apple.com/access/integrations/api (Users and Access → Integrations → App Store
     Connect API → Team Keys). If Apple asks for sign-in, the owner signs in.
  2. Note the role of key `2Y3PY6KS32` in the list. Click **+**, type the name `hoss-ci`, pick the same role.
  3. **Stop.** Tell the owner: "Click Generate, then Download API Key. Apple allows this download only once.
     Tell me the new Key ID shown in the list." Wait for "done" and the Key ID.
  4. Run `HOSS_YES=1 bash infra/scripts/hoss-owner.sh release-key --p8 ~/Downloads/AuthKey_<NEWID>.p8 --new-key-id <NEWID>`.
     This sets the new key in both environments and updates `ASC_KEY_ID`.
  5. Tell the owner to keep the `.p8` in their password manager, then delete the file (`rm -P` the path).
     Revoking the old key can wait until a TestFlight release has uploaded with the new one.
- Check: https://github.com/david-acm/hoss/settings/environments shows `ios-signing` with **no** required reviewer
  and the secret `ASC_API_KEY_P8`, and `testflight-status` with "Selected branches: main" and the same secret. If
  `ios-signing` has a reviewer, tell the owner: every release would wait for it; they remove it on that page.

### 3. `shots-branch`: delete a leftover branch
- Run `bash infra/scripts/hoss-owner.sh shots-branch`. It asks before deleting: **the owner answers.**

### 4. `security`: Dependabot alerts on, CodeQL default setup off
- Run `HOSS_YES=1 bash infra/scripts/hoss-owner.sh security`. No human needed.

### 5. `old-env`: only after Claude says PR #155 is merged
- Run `bash infra/scripts/hoss-owner.sh old-env`. It refuses if #155 isn't merged yet, or while a release still waits to upload through `testflight`; that's fine, skip. It asks before
  deleting the unused `testflight` environment: **the owner answers.**

### 6. `dev` (optional, only if the owner says go)
- Run `HOSS_YES=1 bash infra/scripts/hoss-owner.sh dev`.
- When it prints `HUMAN:` about Azure: open https://microsoft.com/devicelogin and tell the owner "Enter the
  code the terminal shows, sign in with the account that owns the Hoss subscription, approve MFA."
- The first dev deploy takes 15–25 minutes. Report the URL it prints.

### 7. `inbox-key` (optional, only if the owner says go)
- Run `HOSS_YES=1 bash infra/scripts/hoss-owner.sh inbox-key`. No Azure sign-in; if a key already exists it asks before
  replacing it: **the owner answers** (replacing it locks out the old key at the next deploy).
- The key is saved to `~/.hoss-feedback-inbox-key`. **Don't open that file.** Tell the owner the inbox opens at
  the production site's `/feedback-inbox#key=` followed by that file's contents, which they copy themselves.

### 8. `privacy` (the owner's legal details; only if the owner says go)
- Open a terminal the owner can see and run `bash infra/scripts/hoss-owner.sh privacy` for them, **without** `HOSS_YES`.
- **The owner types the 8 answers** (operator name, contact email, jurisdiction; the other five have defaults
  they can accept with Enter) and answers "open a PR?" themselves. You don't type or suggest any of them.
- Report the PR link it prints. Claude reviews and merges it.

## Report back

Finish with `bash infra/scripts/hoss-owner.sh status` and send the owner its output, plus:
- each step: done, skipped (why), or waiting on the owner (what exactly);
- any `ERROR:` line, word for word;
- for a new key: the new Key ID (never the key itself).
