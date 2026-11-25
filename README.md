<div align="center">

<!-- <img src="readme/icon.png" alt="RakuHon icon" width="150" /> -->

<h1>RakuHon</h1>

<p><sub>Raku (楽) for comfort, hon (本) for book.</sub></p>

<p><strong>A modern Manga Reader app with a self-hosted server.</strong></p>

<a href="https://discord.gg/czx7XYSAs5" target="_blank" rel="noopener noreferrer"><img src="https://img.shields.io/badge/Discord-5865F2?style=flat&amp;logo=discord&amp;logoColor=white" alt="Discord" height="24" /></a>
<a href="LICENSE"><img src="https://img.shields.io/badge/CC%20BY--NC--SA%204.0-6B7280?style=flat&amp;logo=creativecommons&amp;logoColor=white" alt="License: CC BY-NC-SA 4.0" height="20" /></a>
<a href="https://unity.com/" target="_blank" rel="noopener noreferrer"><img src="https://img.shields.io/badge/Unity-1F1F1F?style=flat&amp;logo=unity&amp;logoColor=white" alt="Unity" height="24" /></a>
<a href="https://dotnet.microsoft.com/" target="_blank" rel="noopener noreferrer"><img src="https://img.shields.io/badge/.NET-512BD4?style=flat&amp;logo=dotnet&amp;logoColor=white" alt=".NET" height="24" /></a>
<a href="https://www.litedb.org/" target="_blank" rel="noopener noreferrer"><img src="https://img.shields.io/badge/LiteDB-0D9488?style=flat" alt="LiteDB" height="24" /></a>
<a href="https://anilist.co/" target="_blank" rel="noopener noreferrer"><img src="https://img.shields.io/badge/AniList-02A9FF?style=flat&amp;logo=anilist&amp;logoColor=white" alt="AniList" height="24" /></a>
<a href="https://github.com/impishlucy/RakuHon/releases/latest"><img src="https://img.shields.io/github/v/release/impishlucy/RakuHon?style=flat&amp;logo=github&amp;logoColor=white&amp;label=release&amp;labelColor=1F2937&amp;color=22C55E&amp;sort=semver&amp;display_name=tag&amp;include_prereleases" alt="Latest release" height="24" /></a>

</div>

<table>
<tr>
<td>
<strong>Heavy WIP, nothing works yet.</strong> The repository is new and the code is still being written. There are no builds or releases, so treat everything below as the plan rather than a feature list.
</td>
</tr>
<tr>
<td>
<strong>Made for e-readers, untested on them.</strong> E-Ink mode is high contrast with no animations, but I do not own the hardware, so compatibility is not guaranteed. Linux based readers will likely be rough. Reports from owners are very welcome.
</td>
</tr>
</table>

<h2>What is it?</h2>

<p>It comes in two parts: a server that runs on a Linux machine at home, and an app for your phone or tablet that reads from it.</p>

<p>The server watches a folder of CBZ files. Add or remove something and the library updates itself.<br>Series are matched against AniList using the folder name, which is where the covers and descriptions come from.</p>

<p>The app stays a few chapters ahead of you and cleans up after you. You can leave the house with no signal and keep reading,<br>and once you are back your progress goes to the server, which can pass it on to AniList.</p>

<p>RakuHon does not include any manga and does not fetch it from anywhere. You bring the files.</p>

<h3>Where it fits</h3>

<p>While current Manga servers already do self-hosted manga well; their UI is Browser based,<br>which needs a modern browser (not compatible with E-Readers) and don't work offline.</p>

<p>Thats why I started RakuHon, cuz I wanted a native app instead of a web reader.<br>E-Reader support & Offline reading is the default here, rather than something you have to set up.</p>

<table>
<tr>
<th align="left"></th>
<th align="left">Komga / Kavita</th>
<th align="left">RakuHon (planned)</th>
</tr>
<tr>
<td><strong>Where you read</strong></td>
<td>Browser / WebApp</td>
<td>Native app</td>
</tr>
<tr>
<td><strong>Offline</strong></td>
<td>Not natively</td>
<td>Built in, the chapter cache manages itself</td>
</tr>
<tr>
<td><strong>E-Readers</strong></td>
<td>E-Readers don't support WebApps</td>
<td>Native, build in mode</td>
</tr>
<tr>
<td><strong>Metadata</strong></td>
<td>Generic comic metadata</td>
<td>AniList, the library is built around Manga</td>
</tr>
</table>

<h2>Screenshots</h2>

<p><em>Nothing to show yet.</em></p>

<!--
<table>
<tr>
<td align="center" width="50%">
<img src="readme/library.png" alt="Library view with covers, search and filters" width="100%" /><br />
<sub><strong>Library</strong></sub>
</td>
<td align="center" width="50%">
<img src="readme/series.png" alt="Series page with AniList metadata and chapter list" width="100%" /><br />
<sub><strong>Series page</strong></sub>
</td>
</tr>
<tr>
<td align="center" width="50%">
<img src="readme/reader-modern.png" alt="Reader in Modern mode on a tablet" width="100%" /><br />
<sub><strong>Reader, Modern mode</strong></sub>
</td>
<td align="center" width="50%">
<img src="readme/reader-eink.png" alt="Reader in high contrast E-Ink mode" width="100%" /><br />
<sub><strong>Reader, E-Ink mode</strong></sub>
</td>
</tr>
</table>
-->
<h2>Features</h2>

<p><em>This is the plan. None of it is built yet, and the <a href="#roadmap">roadmap</a> has the order I want to build it in.</em></p>

<h3>Server</h3>

<ul>
<li>A plain Linux binary built on .NET 10 with ASP.NET REST API.</li>
<li>Configuration is a single <code>.env</code> file pointing at your manga folder.</li>
<li>The library scans once on first start, on file changes or whenever you trigger it manually.</li>
<li>Folder names are resolved against AniList through <code>Kavita.AniListNet</code> to fill in info.</li>
<li>LiteDB used for Accounts (Settings, Favorites, Reading Progress) and Library information.</li>
<li>Multiple users with JWT login and optional two-factor authentication.</li>
<li>A REST API serves metadata, CBZ files and progress sync.</li>
<li>The server can push your read progress to your AniList account through <code>Kavita.AniListNet</code>.</li>
</ul>

<h3>App</h3>

<ul>
<li>A native Unity client using 2D URP, built for Android, iOS and Linux ARM. Phones and E-Readers come first.</li>
<li>Library page with search, filters, sorting, favourites and collections.</li>
<li>Continue reading plus read and unread state, so you know where you stopped, even if offline.</li>
<li>Local Library info with latest received AniList metadata and the chapter list.</li>
<li>LiteDB used for keeping track of Reading Progress locally to update the Server later, even if currently offline.</li>
<li>Reader with right-to-left manga direction, vertical webtoon scroll, double-page spreads on tablets, fit width, original size, zoom and pan, and page jumping.</li>
<li>Two interface modes: Modern for phones and tablets, and a high contrast black and white one for e-readers.</li>
<li>The client holds at 0 fps until something actually changes, to have near 0 Battery usage.</li>
<li>Modern mode has color and animations, while E-Ink mode is black n white and has no animations.</li>
<li>One user per device, logged in to your server.</li>
</ul>

<h3>Offline and sync</h3>

<ul>
<li>The app keeps the next unread chapters on the device. Five by default, configurable in app.</li>
<li>Finished chapters are deleted when the next one is fetched, so offline mode keeps updated, without eating your storage.</li>
<li>Progress is written locally first. It tries to sync when you make new progress, when the app starts, and when you trigger it.</li>
</ul>

<h2>Disclaimer</h2>

<p>RakuHon does not provide, host, scrape or download licensed works. It ships without content.</p>

<ul>
<li>What you put in your library is <u>not</u> my responsibility.</li>
<li>DRM protected content are <u>not</u> supported and will not be.</li>
<li>The project is <u>not</u> affiliated with any forks, im <u>not</u> responsible for their changes.</li>
<li>The license is <u>non-commercial</u>. See <a href="#license-and-attribution">License and attribution</a>.</li>
</ul>

<h2>How it works</h2>

```mermaid
flowchart LR
    FILES["Your manga folder<br/>Series/chapter.cbz"]

    subgraph SERVER["RakuHon Server, .NET 10, Linux x64"]
        WATCH["Folder scanner<br/>and FileSystemWatcher"]
        DB[("LiteDB<br/>library, users, progress")]
        API["REST API<br/>JWT, optional 2FA<br/>port 5000"]
        WATCH --> DB
        DB <--> API
    end

    subgraph CLIENT["RakuHon App, Unity"]
        CACHE[("Rolling CBZ cache<br/>and local progress")]
        UI["Library and reader<br/>Modern or E-Ink mode"]
        CACHE <--> UI
    end

    ANILIST["AniList"]

    FILES --> WATCH
    API <-->|"metadata and read progress"| ANILIST
    API <-->|"CBZ files, metadata, progress"| CACHE
```

<ol>
<li>You drop CBZ files into your manga folder, one subfolder per series.</li>
<li>The server scans on first start and watches the folder afterwards, so the library keeps itself current.</li>
<li>Folder names are matched against AniList to fill in metadata.</li>
<li>The app logs in over REST, browses the library and pulls the next unread chapters into its cache.</li>
<li>You read while the cache refills and empties behind you. Progress goes back to the server, which can send it to AniList.</li>
</ol>

<h2>Quick start</h2>

<p><strong>This is the intended shape of an install, not a working guide.</strong> There are no builds yet.</p>

<h3>Server (Linux x64)</h3>

<ol>
<li>Install the .NET 10 runtime. Microsoft has a <a href="https://learn.microsoft.com/en-us/dotnet/core/install/linux-debian?tabs=dotnet10">Linux install guide</a>.</li>
<li>Download the server binary from the releases page and make it executable.</li>
<li>Create a <code>.env</code> file next to it pointing at your manga folder.</li>
<li>Run it. The server listens on port <strong>5000</strong>.</li>
</ol>

<pre><code>chmod +x RakuHon.Server
./RakuHon.Server</code></pre>

<p>If you want it running as a service, here is an example systemd unit. It is not part of the release archive.</p>

<pre><code>[Unit]
Description=RakuHon Server
After=network.target

[Service]
Type=simple
User=rakuhon
WorkingDirectory=/opt/rakuhon
EnvironmentFile=/opt/rakuhon/.env
ExecStart=/opt/rakuhon/RakuHon.Server
Restart=on-failure

[Install]
WantedBy=multi-user.target</code></pre>

<pre><code>sudo systemctl enable --now rakuhon</code></pre>

<h3>App (phone or tablet)</h3>

<ol>
<li>Install the APK on Android or the IPA on iOS.</li>
<li>Enter your server URL and log in.</li>
<li>Open a series. The first chapters get cached, then the reader opens.</li>
</ol>

<h3>Reaching it outside your LAN</h3>

<p>Put a domain with TLS in front of the server using a reverse proxy such as nginx, or a containerised proxy if you prefer, pointing at <code>127.0.0.1:5000</code>. Do not expose port 5000 to the internet on its own.</p>

<p>The server itself ships as a plain .NET Linux application. No Docker image is planned or needed.</p>

<h2>Configuration</h2>

<p>Configuration lives in a <code>.env</code> file next to the server binary. There is exactly one setting so far.</p>

<pre><code>MANGA_PATH=/srv/manga</code></pre>

<table>
<tr>
<th align="left">Key</th>
<th align="left">Default</th>
<th align="left">Description</th>
</tr>
<tr>
<td><code>MANGA_PATH</code></td>
<td>none</td>
<td>Absolute path to the folder holding your manga series. Required.</td>
</tr>
</table>

<h3>Folder layout</h3>

<p>Every series needs its own parent folder named after the series, because that name is what gets matched against AniList. Chapter file names are flexible. Loose CBZ files sitting directly in the root are ignored.</p>

<pre><code>manga/
├── One Piece/
│   ├── ch001.cbz
│   ├── ch002.cbz
│   └── ch003.cbz
├── Frieren/
│   ├── chapter-001.cbz
│   └── chapter-002.cbz
└── Chainsaw Man/
    └── 001.cbz</code></pre>

<h3>Requirements</h3>

<table>
<tr>
<th align="left"></th>
<th align="left">Server</th>
<th align="left">App</th>
</tr>
<tr>
<td><strong>Platform</strong></td>
<td>Linux x64</td>
<td>Android 8.0+, iOS 16+, Linux ARM (experimental)</td>
</tr>
<tr>
<td><strong>Memory</strong></td>
<td>1 GB RAM</td>
<td>1 GB RAM</td>
</tr>
<tr>
<td><strong>CPU</strong></td>
<td>1 core</td>
<td>Yes</td>
</tr>
<tr>
<td><strong>Storage</strong></td>
<td>4GB (App & DB) + Manga Library</td>
<td>1 to 2 GB free for the chapter cache</td>
</tr>
<tr>
<td><strong>Runtime</strong></td>
<td>.NET 10</td>
<td>none</td>
</tr>
</table>

<h2>The reader</h2>

<h3>Two modes</h3>

<table>
<tr>
<th align="left"></th>
<th align="left">Modern</th>
<th align="left">E-Ink</th>
</tr>
<tr>
<td><strong>Made for</strong></td>
<td>Phones and tablets</td>
<td>E-readers and e-ink tablets</td>
</tr>
<tr>
<td><strong>Look</strong></td>
<td>Full colour, modern UI</td>
<td>High contrast, black and white</td>
</tr>
<tr>
<td><strong>Animations</strong></td>
<td>Yes</td>
<td>No</td>
</tr>
<tr>
<td><strong>Screen updates</strong></td>
<td>Static & 60 FPS Animations</td>
<td>Instant Refresh</td>
</tr>
</table>

<p>Both modes idle at 0 fps through Unity's <code>OnDemandRendering</code>. A page you are looking at costs nothing to keep on screen, which is what makes the reader viable on e-ink and easy on batteries everywhere else.</p>

<h3>Reading controls</h3>

<ul>
<li>Right-to-left page direction for manga</li>
<li>Vertical webtoon scroll</li>
<li>Double-page spreads on tablets</li>
<li>Fit width and original size</li>
<li>Zoom and pan</li>
<li>Page jumping</li>
</ul>

<h3>What the dynamic cache does</h3>

<ol>
<li>You open a series and the app fetches the next five unread chapters, or however many you configured.</li>
<li>Once they are on the device the first one opens, so nothing waits on the network mid read.</li>
<li>When you finish a chapter it gets marked read, removed from the device, and the next unread one downloads.</li>
<li>You can go offline at any point and continue where you left off (atleast till what's cached is exhausted).</li>
<li>Opening a finished chapter fetches it again.</li>
</ol>

<p>Progress is stored locally the moment it happens, synced with the server tries on new progress, on app start, and whenever you trigger a sync yourself.</p>

<h2>E-ink notes</h2>

<p>E-ink is a real target for this project, it is also a part I cannot verify myself.</p>

<ul>
<li>E-Ink mode has to be selected in the app upon setup. It gives you high contrast black and white,<br>no animations, and 1 Frame screen updates when content changes.</li>
<li>I do not own any e-ink device, so compatibility or stability is not guaranteed, please open issues.</li>
<li>Android readers running 8.0 or newer are the realistic target.</li>
<li>Linux reader builds are expected to be highly unstable, if they run at all.</li>
<li>Plain CBZ files only, no DRM.</li>
</ul>

<p>If you own an e-reader and are willing to try builds once they exist, reports about refresh behaviour, ghosting, contrast, input lag and crashes are useful things this project can get.</p>

<h2>Roadmap</h2>

<p>No dates and no ETAs. This is a project mostly built around my own reading habits.</p>

<table>
<tr>
<th align="left">Phase</th>
<th align="left">Focus</th>
<th align="left">Status</th>
</tr>
<tr>
<td><strong>0: Foundations</strong></td>
<td>Server & App skeleton, <code>.env</code> loading, db / anilist integrations, basic folder scan and watcher</td>
<td>Planned</td>
</tr>
<tr>
<td><strong>1: Basic server and app</strong></td>
<td>Basic user system with JWT login, CBZ download, opening cbz</td>
<td>Planned</td>
</tr>
<tr>
<td><strong>2: Reader</strong></td>
<td>Manga reader (displaying the images, RTL navigation & progress tracking)</td>
<td>Planned</td>
</tr>
<tr>
<td><strong>3: Library</strong></td>
<td>Library page, series page, search, filters, sorting, continue reading</td>
<td>Planned</td>
</tr>
<tr>
<td><strong>4: AniList metadata</strong></td>
<td>Folder name matching, covers, descriptions, tags and genres</td>
<td>Planned</td>
</tr>
<tr>
<td><strong>5: Tracking and sync</strong></td>
<td>On device progress tracking, local storage, sync back to the server</td>
<td>Planned</td>
</tr>

<tr>
<td><strong>5: AniList syncing</strong></td>
<td>Sending server side read progress to AniList</td>
<td>Planned</td>
</tr>
<tr>
<td><strong>6: Refinement</strong></td>
<td>Optional 2FA, favourites and collections, E-Ink tuning, tablet spreads, webtoon scroll</td>
<td>Planned</td>
</tr>
</table>

<h2>FAQ</h2>

<details>
<summary><strong>Can I use it right now?</strong></summary>
<p>No. It nowhere near usable.</p>
</details>

<details>
<summary><strong>Does it download manga or connect to sources?</strong></summary>
<p>No. There are no sources, scrapers or downloaders. You supply the CBZ files and RakuHon organises and uses them.</p>
</details>

<details>
<summary><strong>Why Unity for a reader?</strong></summary>
<p>One codebase covers Android, iOS and Linux ARM (maybe even PC later), and the URP renderer is happy with serving 0 FPS if used correctly.</p>
</details>

<details>
<summary><strong>Why no Docker?</strong></summary>
<p>Why always Docker ? A binary plus an optional systemd unit does the same job.</p>
</details>

<details>
<summary><strong>Why not just use Komga or Kavita?</strong></summary>
<p>You can, they are good projects. RakuHon exists because I want a native, offline ready client with an e-reader mode and a library shaped around Manga.</p>
</details>

<details>
<summary><strong>What about, EPUB, PDF or PNG?</strong></summary>
<p>CBZ only. Other formats will never be supported, to keep the App / Server simple.</p>
</details>

<details>
<summary><strong>What about western comics?</strong></summary>
<p>Better to use Komga or Kavita. Non Manga cbz will work with RakuKon, but they will have 0 Metadata.</p>
</details>

<details>
<summary><strong>Multiple users?</strong></summary>
<p>The server supports several users with login and optional 2FA. The app is planned as one user per device.</p>
</details>

<details>
<summary><strong>Desktop reader?</strong></summary>
<p>Phones and tablets come first, a desktop client only gets implemented afterwards and only if there is enough demand for it.</p>
</details>

<details>
<summary><strong>Will it work on my e-reader?</strong></summary>
<p>Modern & Android based ? Very likely, that's supported. (Check the [Requirements](#requirements)) | Linux based ? Try it, not much info on those.</p>
</details>

<details>
<summary><strong>Can I fork it?</strong></summary>
<p>Yes, under CC BY-NC-SA 4.0, which means non-commercial, share alike and with attribution. Forks may not use RakuHon in their name, or remove my links from the info page.</p>
</details>

<h2>Limitations</h2>

<ul>
<li>CBZ only, so no CBR, PNG, JPG, PDF or EPUB.</li>
<li>Metadata comes from AniList and is matched on folder names, so naming matters and non manga content gets nothing.</li>
<li>Every series needs its own parent folder. Loose files in the root are ignored.</li>
<li>No Comic Info -> No <code>ComicInfo.xml</code> parsing.</li>
<li>The Linux based client is provided as is, without much support.</li>
<li>E-ink behaviour is not tested on real hardware.</li>
<li>No DRM support and no sources.</li>
<li>English only, with no localisation planned.</li>
</ul>

<h2>Contributing</h2>

<p>RakuHon is a personal project built mainly for my own preferences, so contributions are closed for now.</p>

<ul>
<li><strong>Pull requests:</strong> not accepted unless I explicitly ask for help with a specific issue.</li>
<li><strong>Feature requests:</strong> not at this point, possibly later.</li>
<li><strong>Issues and bug reports:</strong> will open once there is something to run. E-reader reports in particular will be wanted.</li>
</ul>

<p>For questions and general discussion there is also a <a href="https://discord.gg/czx7XYSAs5">Discord</a>.</p>

<h2>License and attribution</h2>

<p>RakuHon is licensed under the <a href="https://creativecommons.org/licenses/by-nc-sa/4.0/">Creative Commons Attribution-NonCommercial-ShareAlike 4.0 International</a> license. The full text is in <a href="LICENSE">LICENSE</a>.</p>

<ul>
<li><strong>Credit:</strong> link to <a href="https://github.com/impishlucy">impishlucy</a> on GitHub.</li>
<li><strong>Keep the references intact:</strong> the credits and links in the About sections of the app and the server may not be changed or removed.</li>
<li><strong>Naming:</strong> derivative projects may not use RakuHon in their name.</li>
<li><strong>Non-commercial:</strong> no commercial use.</li>
<li><strong>ShareAlike:</strong> derivatives must carry the same license.</li>
</ul>

<h2>Credits</h2>

<ul>
<li><a href="https://anilist.co/">AniList</a> for metadata and progress tracking</li>
<li><a href="https://github.com/Kareadita/Kavita">Kavita.AniListNet</a>, a updated AniList library by the Kavita team</li>
<li><a href="https://www.litedb.org/">LiteDB</a> as the embedded database</li>
<li><a href="https://dotnet.microsoft.com/">.NET</a> for the server runtime and API</li>
<li><a href="https://unity.com/">Unity</a> as the client engine</li>
</ul>

<hr />

<div align="center">
<sub>RakuHon is built by <a href="https://github.com/impishlucy">impishlucy</a>.</sub>
</div>
