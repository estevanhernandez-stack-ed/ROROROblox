# Campaign ids on Store links

Every link to the Store page that RoRoRo controls carries `?cid=<id>`, so the Store's channel
report (`customCampaignId`, read by `scripts/store-analytics/store_analytics.py`) can say where a
page view started. A link without one lands in the report as no campaign at all.

The link: `https://apps.microsoft.com/detail/9NMJCS390KWB?cid=<id>`

| Id | Where the link is | State |
|---|---|---|
| `github-readme` | `README.md`, both Store links | live |
| `github-pages` | `docs/index.md`, the hero button and the Install section | added 2026-12-11, live when that merges |
| `github-faq` | `docs/support/faq.md` | added 2026-12-11, live when that merges |
| `youtube` | the video description (`docs/videos/youtube-1.36.md`) | written there; whether the posted description carries it was not checked |
| `youtube-urtask` | the Ur Task walkthrough's description (upload sheet in the private ps99-ops repo, `docs/video/2026-12-13-walkthrough-youtube-upload.md`) | written 2026-12-13; the upload is the owner's |
| `tiktok` | the hook clip's caption (`docs/videos/hook-cut/rororo-hook-script.md`) | written; the clip is the owner's post |
| `discord` | clan release posts | **owed:** the posts are the owner's, and the template in the release playbook's Phase 8 does not carry one yet |
| `hub` | the product page on 626labs.dev | **owed:** another repo |
| `plugin-<name>` | each plugin's README (`plugin-ur-task`, `plugin-ur-afk`, `plugin-ur-score`) | **owed:** other repos |

Rules: lower case, hyphens, one id per surface, and never reuse an id for a second place. Links
the app itself opens (`ms-windows-store://`) take no id; they do not pass through the web page.
Add a row here in the same change that adds a link.
