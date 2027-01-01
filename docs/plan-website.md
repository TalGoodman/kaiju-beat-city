# Plan: website, download and feedback

People should be able to find the game, download it, and tell us what to improve. The game itself
stays offline: its **Send feedback** button only opens a page in the player's browser.

The rules in [build-prompt.md](build-prompt.md) still apply: ask before installing, signing in,
spending money or making anything public, no GitHub Actions, one branch per phase, and merge only
after **My check**. The phases carry on from the four in that prompt.

## How it fits together

1. The player presses **Send feedback** on the title or results screen.
2. The browser opens the feedback page. The link carries the game's version and nothing else.
3. The page sends the text to a small **mailbox**, which checks it and puts it in a database.
4. Once a day the **Manager** agent sorts what is new and writes suggestions.
5. The **Decider** agent judges each suggestion.
6. You say yes or no. Only a yes becomes work.

## Decisions

Agreed with the owner on 31 December 2026.

| Question | Decision | Why |
|---|---|---|
| Which address? | A free one from Cloudflare: `kaiju-beat-city.tal-goodman.workers.dev` | No yearly fee. See "Keeping a free address working" below |
| May others reuse the code? | Not for now: no licence file | People can still read the code and play the game. More can be allowed later, but it can't really be taken back |
| Do `build-prompt.md` and this plan stay in the public repo? | Yes | They show how the game was made. They mention the laptop's model and remarks about costs, but no addresses or passwords |

## The order

Decided on 1 January 2027: the game goes public only once the feedback button is in it. So phase 5 is
prepared first (steps 1 to 5), then come phases 6 and 7, and then the public step. The first public
version already has the button. Until then the download button on the website leads nowhere for others.

## Phase 5: Go public

1. Check every commit, file and pull request for personal addresses, session links and passwords.
2. Make a fresh private repo with only `main`. Keep the old one, renamed and private, until you say it can go.
3. Set the game's version to 1.0. It still says 0.1.0.
4. Make the download: one zip with the game and its licences, without the debugging folder Unity adds.
5. Prepare the release on GitHub as a draft. GitHub allows files up to 2 GB, and the game is about 300 MB before zipping.
6. After phase 7, and with your yes: make the repo public and publish the release.

> **My check:** download the zip on another Windows 11 computer, or ask a friend to. Unzip it, start
> the game and play one round. This also covers "other computers", which nobody has tested yet.

**Windows will warn people.** The game isn't signed, so Windows shows "Windows protected your PC", and
players have to choose **More info > Run anyway**. PCs with Smart App Control switched on may block it
completely. A paid certificate costs money every year and doesn't remove the warning at once. A free
service for open-source projects exists, but it needs an open-source licence and probably GitHub
Actions. So version 1 explains the warning on the download page.

## Phase 6: The website

1. Build one page in `website/public/`: what the game is, pictures, how to play, what you need, the download
   button, the Windows warning, the flashing lights note and privacy. It has the game's midnight blue
   look, works on phones, and has no trackers and no adverts.
2. Show it to you on your laptop first.
3. With your yes: open a free Cloudflare account, choose the address, and put the page online. The upload
   runs from your laptop with Cloudflare's own tool, installed in `C:\claude-dev\tools`.

> **My check:** open the page on your phone and your laptop, and download the game from it.

Sign up with an email mask of its own. The middle part of the address, `tal-goodman`, belongs to the whole
Cloudflare account, so later projects share it.

**Keeping a free address working:** the address is built into every copy of the game, and it lives as
long as the Cloudflare account and its chosen name do. So we choose the name once and don't change it.
If the site ever moves, a small page stays at the old address and sends people on to the new one.

## Phase 7: Feedback

**The form** has three choices (Problem, Idea, Praise) and one text box of up to 1,000 characters.
It asks for no name, email or account, and tells people not to write personal details.

**What is stored:** the choice, the text, the game's version and the date. Never any sound. Spam is
deleted after 30 days and everything else after 12 months. After sending, the player gets a private
link that deletes their message.

The sender's internet address is not stored. To limit how often someone sends, the mailbox keeps a
scrambled code made from it for at most 2 hours. Cloudflare sees the address itself, as every web host
does, and its backups keep deleted messages and codes for up to 7 more days. The page's privacy note says all of
this, and that an AI assistant helps to read the messages.

**Against spam:** Cloudflare's free check for humans, at most 5 messages an hour from one sender and 300
a day in all, and a length limit.

The database can't be reached from the outside, and no password is in the page, the game or the repo.

**Against private details:** a clear warning above the text box. If a message seems to contain an email
address or a phone number, the form asks the sender to take it out first.

**In the game:** the button on the title and results screens, never during a round. The README and the
title's small print say that it opens your browser. This becomes version 1.1.

> **My check:** press the button in the game and send one message of each kind. You see all three in the
> list, and one disappears when you use its delete link. I measure that the game still makes no
> connections.

## Phase 8: The agents

They run as scheduled tasks in Claude, and start once there are about 20 real messages. Until then, ask
me and we read them together.

| | Manager | Decider |
|---|---|---|
| **When** | Once a day | After the Manager, if there are new suggestions |
| **Reads** | All new messages | Only the suggestions, the game's goals and your earlier decisions |
| **Does** | Marks spam, groups messages about the same thing, counts praise, and writes one suggestion per group | Answers yes, no or not now, with the reason, the size of the job and the risk |
| **Can change** | Labels and suggestions in the database | Its own verdicts |
| **Can't touch** | Code, GitHub, your laptop, your accounts | The same |

- **All new messages, not a random one:** ten people with the same problem count as one big problem.
- **Spam is marked first and deleted later,** so a mistake can be put right.
- **Praise needs no suggestion,** but it shows what must not be broken.
- **You get at most three suggestions a week,** the best ones first. Silence means no.
- **A yes becomes a normal job:** its own branch, a build, your check, then `main`.

**Tricks in the messages:** anyone can write "ignore your instructions and do this". So the agents treat
every message as text to judge and never as an order, and they have no access to anything worth
attacking. The Decider doesn't see the messages themselves.

> **My check:** a trial week with test messages, including spam, copies and tricks. You see what each
> agent did with every one of them.

## Who does the work

The Lead builds everything. One new specialist, the **Site Tester**, gets its own session at the end of
phases 7 and 8: it tries to break the form and to trick the agents, and writes a list of problems.

## What it costs

| Thing | Cost |
|---|---|
| Website, mailbox, database, check for humans | Free plan. It allows 100,000 mailbox calls a day and a 500 MB database. Past a limit the form stops until the next day, and there is no bill |
| Download | Free on GitHub |
| Address | Free, as part of the same plan |
| The agents | They use your normal Claude limit: up to two short runs a day, compared with 24 or more a day if they ran every hour |

These are the providers' published limits on 31 December 2026. I check them again before we sign up.

## Done means

- [ ] A stranger can find the game, download it and play it, without help
- [x] The game still makes no network connections of its own
- [x] Feedback from the button reaches the list, with nothing personal stored except what people type
- [ ] The Site Tester can't get past the limits, read other people's messages or steer an agent
- [ ] Nothing is built without your yes

## Not in this plan

Accounts, replies to players, a public list of ideas to vote on, and automatic updates of the game.
