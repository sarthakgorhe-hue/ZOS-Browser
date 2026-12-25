# ZOS Browser 1.2.1

A portable Windows file manager for cataloged z/OS data sets. For IBM Z Xplore, extract the ZIP, open **ZOS-Browser.exe** and go to **section 2**. You can try the offline demo without an account.

![Explorer showing sample data sets](tests/Explorer.png)

## 1. Run the app and try the optional demo

1. Extract the entire ZIP to a folder you can write to. Open **ZOS-Browser.exe**. You can also copy just this executable to another supported Windows PC.
2. Choose **Explore offline demo**. No account, network, installer or local server is required for the demo.
3. Double-click **DEMO.CBL**, then **PAYMENT**. Search for `DISPLAY`. Press Esc to close the viewer and Alt+Left to return to the catalog.
4. Open **DEMO.REPORT.DAILY**. Choose **Next 200** to view records 201–400.
5. Select **DEMO.DATA.INPUT**, click **Copy**, then **Paste**. Enter `DEMO.TEST.INPUT` and choose **Create copy**. With the new row selected, choose **Move**, enter `DEMO.ARCHIVE.INPUT` and confirm. You can practice **Rename** the same way.
6. Click a column header twice to reverse its sort order. Try **Pin** in a library and **Activity** to see your session actions.
7. Choose **Disconnect** to discard demo changes and return to sign-in.

The target is Windows 11 x64 with .NET Framework 4.8 or 4.8.1 and WPF. The program uses the Windows desktop framework. No separate Zowe CLI, Node.js, Java, Python, VS Code, database or web server is required. The executable is unsigned. Follow your organization's software review and signing process before using it with a corporate system. The source and build instructions are included.

## 2. Connect to IBM Z Xplore and browse data sets

### First connection

![Connection screen](tests/Connect.png)

1. Open **ZOS-Browser.exe** and select **IBM Z Xplore**. Choose the preset first because it clears the ID, password and filter.
2. Check the host and port against the table below. Leave the password blank and select **Test connection**. This requests [z/OSMF information](https://204.90.115.200:10443/zosmf/info) without sending your mainframe ID or password.
3. Read the result. If the app confirms z/OSMF over verified HTTPS, close the test window and continue to step 4. If Windows cannot verify the certificate, follow **Certificate warning** below before entering credentials. If the connection is refused, check the port in **Troubleshoot**.
4. Enter your **mainframe user ID** and password. Leave **Data set filter** blank to start with your own data sets. Keep **Read-only session** checked and select **Connect**.
5. Confirm your ID and server in the sidebar. The **Data sets** view should list names starting with your ID. For example, an ID of `Z12345` produces the filter `Z12345.**`. Substitute your own ID in the examples.
6. Double-click a library such as `Z12345.CBL` or `Z12345.JCL`, if present. Double-click a member to view its text. Press **Ctrl+F** to search the current page, **Esc** to close the viewer and **Alt+Left** to return to the catalog.
7. To change the catalog search, enter a pattern such as `Z12345.TEST.**` in the address field and select **Browse**. The smaller **Filter list** box narrows only the rows already loaded. Use **F5** to refresh.

| Setting | IBM Z Xplore value |
| --- | --- |
| Host name or IPv4 address | `204.90.115.200` |
| HTTPS port | **10443** for z/OSMF. Port 623 serves TN3270. The generic HTTPS default of 443 does not apply to this lab. |
| User ID and password | Use the mainframe credentials issued for the lab. Keep the password private. |
| Data set filter | Blank defaults to `USERID.**` with your ID substituted. |
| Read-only session | Keep checked for browsing. |

### Certificate warning

Windows may report `RemoteCertificateNameMismatch` and `RemoteCertificateChainErrors` together. The first means the address does not match the certificate names. The second means Windows could not validate the certificate chain. Reaching this dialog confirms that a server responded. It does not verify who operates the server or whether your password works.

1. In **Server certificate**, check that the endpoint reads `204.90.115.200:10443`. Review the subject, issuer, validity dates and SHA-256 fingerprint.
2. **Optional export.** Select **Save certificate (.cer)** and choose a new filename. The file contains the public server certificate in DER format. Saving it does not install it or enable sign-in. Do not add the downloaded server certificate to Windows Trusted Root Certification Authorities.
3. Obtain the current server certificate fingerprint from IBM Z Xplore support through an independent, trusted channel. Compare all 64 hexadecimal digits with the displayed SHA-256 value. A second download from the same endpoint cannot establish ownership. If you cannot confirm a match, stop before signing in.
4. After confirming a match, close the test window. Expand **Verified IBM Z Xplore certificate (optional)** on the login screen. Paste the verified SHA-256 fingerprint into the field. The app accepts the digits with or without colons. Enter the fingerprint as text.
5. Select **Test connection** again. Once the test confirms z/OSMF, resume at step 4 under **First connection**.

The optional fingerprint applies only to this lab IP and port. For the exact verified certificate, it can resolve a name mismatch and an untrusted or incomplete issuer chain. An expired certificate or a fingerprint mismatch still blocks access. The value clears on disconnect or an address change. If the certificate changes, verify the replacement independently.

### Reconnect later

Select **IBM Z Xplore**, confirm **10443**, and run **Test connection**. If required, re-enter the verified fingerprint and test again. Enter your credentials, check the filter and select **Connect**. A fresh session starts in read-only mode.

See the [IBM Z Xplore port list](https://www.ibm.com/community/z/advocacy/wp-content/uploads/IBM-Z-Xplore-Overview-Document.pdf#page=10) and [IBM Z Xplore VSC1 guide](https://ibmzxplore-static.s3.eu-gb.cloud-object-storage.appdomain.cloud/VSC1.pdf#page=2).

### Other z/OSMF systems

The login experience resembles a terminal session. The protocol is **z/OSMF REST over HTTPS**. A TN3270 or TN3270E service alone cannot answer these requests. If you only have a terminal address, request the z/OSMF HTTPS hostname, port and data set REST access from your systems team.

| Field | What to enter |
| --- | --- |
| Host name or IPv4 address | The direct z/OSMF server, such as `zosmf.example.org`. Omit the scheme and path. |
| HTTPS port | The site-provided HTTPS port. The initial value 443 is editable. |
| User ID | Your z/OS account, up to eight characters. |
| Password or passphrase | Enter it only in the app. The server must accept HTTP Basic authentication over HTTPS. |
| Data set filter | Leave blank for `USERID.**` or supply a scope like `MYID.TEST.**`. The first qualifier must be explicit. |
| Read-only session | Leave checked on first connection. Disconnect and reconnect with this cleared to enable writes. |

If you use Zowe Explorer or IBM Z Xplore, check the **zosmf** connection profile that already lists your data sets. Reuse its effective host and HTTPS port if it points directly to z/OSMF. The app does not import the profile, retrieve saved passwords, use a gateway path prefix or copy a certificate bypass setting. Verify the endpoint with your site before entering credentials.

1. Connect to the required network or VPN. Verify that Windows trusts the certificate chain and the DNS name matches the certificate.
2. Click **Connect**. The first request lists the specified catalog scope. A successful empty result can mean the filter matched nothing.
3. Compare a known library and member with ISPF or Zowe Explorer. Confirm the signed-in ID and server in the sidebar.
4. If authorized, test a write in a disposable development qualifier. Copy a small sequential data set to a new name, compare its contents, then rename only the test copy. Verify the result independently. Leave production changes to your site's normal change process.

## 3. Operate the explorer

| Action | Result |
| --- | --- |
| Browse | Runs a new catalog query. Use `MYID.**` for descendants or `MYID.TEST.*` for a single wildcard level. |
| Filter list / Ctrl+F | Filters loaded names locally. In the viewer, searches the current page. |
| Click a header | Sorts the displayed rows. The records stored on z/OS stay in their original order. |
| Double-click / Enter | Opens a library or reads text. A library shows member statistics when available. |
| F5 / Alt+Left | Refreshes the current view or returns to the previous one. |
| Copy / Ctrl+C | Stages a reference to one selected item in the session. The host reads the source at paste time. |
| Paste / Ctrl+V | Requests a new destination. Use a full data set name or `MYID.JCL(NEWJOB)` for a member. |
| Rename / F2 | Requests a new data set name or a new member name in the same library. |
| Move / Ctrl+M | Changes a whole data set's qualified catalog name on this system. For example, move `MYID.TEMP.JCL` to `MYID.TEST.JCL`. |
| Pin / Unpin | Saves or removes the current filter or library in this session. |
| Activity | Shows session actions and errors in reverse time order. |

The address field always searches the catalog. The smaller filter searches the current list. While an input field has focus, Ctrl+C and Ctrl+V edit text. Select a table row to use the file shortcuts. After a move or rename, browse the new qualifier if the destination falls outside your current filter. Refresh old pins if their names changed.

**Interpret the columns.** RECFM is the record format, LRECL the logical record length, and Volume the storage volume identifier. Member records, modification dates and user IDs depend on host statistics. Empty cells indicate unavailable values.

## 4. Understand scope and safety

- **Supported items** include ordinary PS sequential data sets, PO partitioned libraries, PDSE libraries reported as PO or PO-E, and conventional named members. Other organizations, detected multi-volume and migrated data sets may show metadata only. There is no VSAM record browser, catalog administration, job submission or USS browser.
- **Text viewing** asks the server to convert up to 200 records per page. The viewer is read-only. It does not display binary or packed fields faithfully. RECFM U preview is disabled. Use text libraries for testing. The app has no record editor or bulk delete.
- **Copy** allocates a fresh dataset with the source as the LIKE model and then invokes the host copy utility. A whole library copy requests all members and alias preservation. A single member copy requires an existing compatible destination library. Member replacement is disabled. Site allocation, security and catalog rules still apply. A copy does not guarantee identical storage placement, permissions, generation history or metadata.
- **Partial operations** are possible. Allocation and copying are separate requests. If copying fails, the target can be empty or incomplete. After any error or timeout, check both names on the host before trying again. The client issues no automatic deletion or retry.
- **Move** uses host rename within the same system. It does not physically relocate volumes or update JCL, programs, references or security profiles. Moving a member between libraries by deleting the original is outside the app's scope. Copy the member and verify it instead.
- **Limits** include one selection at a time, up to 10,000 catalog or member rows per view, a 60-second timeout per request and a 16 MiB response limit. Narrow the filter for large catalogs. Catalog pages use an inclusive start name. Concurrent host changes can affect pagination.
- **Session handling** uses HTTPS with TLS 1.2 and Windows certificate validation by default. Section 2 describes the optional IBM Z Xplore fingerprint check. Automatic redirects and cookies are disabled. Credentials are held in process memory for Basic authentication. The app writes no credential file, session log or content cache. Disconnect disposes the client and clears session state. Managed memory is not guaranteed to be immediately erased. Close the app on shared machines. Interactive SSO, token refresh, client certificates and dedicated MFA prompts are unsupported.

## 5. Architecture

![Windows client, offline demo and z/OSMF request flow](Architecture.svg)

Open **Architecture.svg** in a browser for a scalable diagram.

| Component | Responsibility |
| --- | --- |
| `src/Login.xaml` and `src/Theme.xaml` | Connection fields, read-only default, shared styling and visual identity |
| `src/Explorer.xaml` and `src/Explorer.cs` | Table, sorting, filtering, bookmarks, keyboard commands, navigation and status |
| `src/Program.cs` | Application lifetime, session creation, viewer, input dialogs and error display |
| `src/Catalog.cs` | Dataset and member naming rules, change validation, catalog interface and local demo |
| `src/Zosmf.cs` | HTTPS client, request headers, listing pages, reading records and host changes |
| `src/Connection.cs` | Password-free service test, TLS diagnostics and optional lab certificate verification |
| `src/CertificateView.cs` | Inspect and export the presented server certificate without changing trust settings |
| `tests/Tests.cs` | Offline catalog, simulated HTTP responses and WPF interaction tests |

### How the app was built, step by step

1. Define a shared catalog interface for listing, reading and applying a change. Model member names separately from data set names so operations address the correct object.
2. Implement a memory-only catalog with small COBOL, copybook, JCL, input and report samples. Use it to exercise the UI without a host.
3. Implement the live adapter using the IBM data set REST interface. Encode path components, including national characters such as #. Validate names before making changes.
4. Build the WPF sign-in window and explorer. Bind table columns to typed metadata so numeric fields sort numerically. Load records only when a user opens a file.
5. Keep changes behind both a session permission check and an explicit destination dialog. Stage copies by reference. Execute dataset moves with a single rename request.
6. Embed the XAML views into one executable using the Windows Framework C# compiler. Exercise the same source with offline tests and render the screens for inspection.

All request paths below are relative to `https://HOST:PORT/zosmf/restfiles/ds`.

| Operation | Method and path | Important detail |
| --- | --- | --- |
| List data sets | `GET ?dslevel=MASK` | Request base attributes and use start for paging |
| List members | `GET /LIBRARY/member` | Request member statistics |
| View records | `GET /DSN` or `GET /LIBRARY(MEMBER)` | Text mode and a zero-based, 200-record range |
| Allocate copy target | `POST /NEW.DSN` | Use the source as the LIKE model. Expect HTTP 201. |
| Copy | `PUT /DESTINATION` | Send copy, from-dataset and replace false |
| Rename or move | `PUT /DESTINATION` | Send rename and from-dataset |

## 6. Rebuild and verify

Use Windows PowerShell or PowerShell on a Windows x64 machine with the .NET Framework compiler. From the extracted folder, run the following commands under your normal script policy.

```powershell
.\build.ps1
.\build.ps1 -Test
.\build.ps1 -Screenshots
```

The first command rebuilds the executable. The second builds and runs the tests. The third also renders the login, certificate and explorer screenshots. Close any running copy before rebuilding. The compiler and Windows assemblies are used locally without a package restore.

The included tests cover validation, paging, copy and rename, failure after allocation, authentication errors, read-only enforcement, UI navigation, the paste dialog and viewer paging. They use local data and a simulated HTTP handler. A user confirmed that live data set browsing worked on IBM Z Xplore. Live copy, move and rename operations remain unverified. Check site authorization and test in a disposable development qualifier before making real changes.

## 7. Troubleshoot

| Symptom | Check |
| --- | --- |
| `ConnectionRefused` or a port warning | Select **IBM Z Xplore** and check `204.90.115.200:10443`. Version 1.2.1 corrects a blank port, 443 or 623 when you enter the lab IP. If 10443 itself is refused, check the network and lab availability. A refused connection cannot return a certificate. |
| Certificate name or chain warning | Follow **Certificate warning** in section 2. Exporting a certificate is optional. No password is required for **Test connection**. |
| The connection test returns HTTP 401 or 403 | HTTPS responded, but anonymous access to `/zosmf/info` is restricted. The test did not check your password. Confirm the endpoint and access policy with the lab team. |
| Signed in but no data sets appear | Clear **Filter list**, enter your own ID followed by `.**` in the address field, then select **Browse**. Check the ID in the sidebar and compare the results with Zowe Explorer or ISPF. |
| Connection failed | Verify the VPN, direct hostname, HTTPS port, certificate trust and TLS 1.2 support. Ask your administrator for the approved CA chain if necessary. |
| HTTP 401 or 403 during sign-in or browsing | Check ID, password, site authentication policy and SAF permissions for z/OSMF and the data set. |
| HTTP 404 or an HTML page | Confirm that the direct service exposes `/zosmf/restfiles/ds`. A terminal port, gateway-only URL or SSO page cannot serve this client. |
| HTTP 409 or 500 | Inspect the catalog, locks, target name, space and host service logs. An administrator may need to check z/OSMF or TSO/E availability. |
| Buttons disabled | Check the mode badge, selected type, current library and whether a copy is staged. |
| Unexpected characters | Check the host code page and whether the file contains binary data. Use a host-native tool for binary inspection. |

### IBM reference documentation

- [Catalog listing and base attributes](https://www.ibm.com/docs/en/zos/3.1.0?topic=interface-list-zos-data-sets-system)
- [Library member listing](https://www.ibm.com/docs/en/zos/3.1.0?topic=interface-list-members-zos-data-set)
- [Record retrieval and ranges](https://www.ibm.com/docs/en/zos/3.1.0?topic=interface-retrieve-contents-zos-data-set-member)
- [Sequential and partitioned data set allocation](https://www.ibm.com/docs/en/zos/3.1.0?topic=interface-create-sequential-partitioned-data-set)
- [Copy and rename request formats](https://www.ibm.com/docs/en/zos/3.1.0?topic=interface-zos-data-set-member-utilities)
- [z/OSMF REST service conventions](https://www.ibm.com/docs/en/zos/3.1.0?topic=guide-using-zosmf-rest-services)
