# MediaEditWPF

MediaEditWPF is a Windows GUI application that provides a streamlined, interactive editing experience for common audio/video tasks powered by ffmpeg. It is designed not to hide the power of ffmpeg behind opaque buttons, but to serve as a powerful command generator and process manager for users who are already familiar with the tool's capabilities.

The core design philosophy is to provide robust presets for common scenarios while giving the user maximum freedom. The application favors issuing warnings over raising errors, allowing the user to pass commands to ffmpeg and let the underlying tool make the final determination of validity.


### Screenshots

---

<img width="1266" height="713" alt="image" src="https://github.com/user-attachments/assets/7f37fc5a-f465-4cd5-8f51-43c709eec2be" />

---

<img width="1266" height="709" alt="image" src="https://github.com/user-attachments/assets/63e3648d-7778-4838-abdf-76196093d41c" />

---

<img width="1266" height="713" alt="image" src="https://github.com/user-attachments/assets/89fbe5b9-bf2b-4ae7-b4e5-0b0cd3b281ee" />

---

### Key Features

*   **Interactive Timeline Editing:** For scenarios like Lossless Cut, visually add, remove, and resize segments directly on a timeline that overlays the media preview. Edits on the timeline are bidirectionally synced with a precise timestamp list.
*   **Scenario-Based Workflow:** Switch between distinct editing modes with a single click:
    *   **Lossless Cut:** Cut and merge video clips without re-encoding. Supports both "keep" and "exclude" modes.
    *   **Silence Cut:** Automatically detect and remove silent segments using ffmpeg's `silencedetect` filter.
    *   **Concatenation:** Reorder and merge multiple files using robust methods (TS protocol or demuxer).
    *   **Loudness Normalization:** Adjust audio to EBU R128 standards.
    *   **Remux/Demux:** Change container formats or extract individual streams without re-encoding.
    *   **AI Edit:** (Experimental) Generate ffmpeg commands from natural language prompts via a Chat Completions API.
*   **Batch Processing:** Apply a single set of parameters (e.g., cut segments) to multiple media files simultaneously.
*   **Transparent Command Generation:** Always see the exact ffmpeg command that will be executed before you run it.
*   **Integrated Task Manager:** Monitor real-time progress, view logs for current and past tasks, and see success/failure status at a glance.

---

### Licenses

MediaEditWPF is released under the [LGPLv2.1](https://tldrlegal.com/license/gnu-lesser-general-public-license-v2.1-(lgpl-2.1)) license.

MediaEditWPF has [LibVLCSharp](https://github.com/videolan/libvlcsharp) embedded, which is under the [LGPLv2.1](https://raw.githubusercontent.com/videolan/libvlcsharp/refs/heads/3.x/LICENSE) license.
