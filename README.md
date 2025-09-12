# MediaEditWPF

MediaEditWPF is a Windows GUI application that provides a streamlined, interactive editing experience for common audio/video tasks powered by ffmpeg. It is designed not to hide the power of ffmpeg behind opaque buttons, but to serve as a powerful command generator and process manager for users who are already familiar with the tool's capabilities.

The core design philosophy is to provide robust presets for common scenarios while giving the user maximum freedom. The application favors issuing warnings over raising errors, allowing the user to pass commands to ffmpeg and let the underlying tool make the final determination of validity.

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

