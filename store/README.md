# Microsoft Store packaging

The Windows desktop project can be packaged as a self-contained MSIX for x64 and ARM64. Install Node.js and the .NET 10 SDK on Windows. The packaging script restores Microsoft's SDK Build Tools from NuGet and uses MakeAppx.

Reserve the app name in Partner Center and copy the exact Package/Identity/Name, Package/Identity/Publisher and Package/Properties/PublisherDisplayName values from Product identity. Then run from the repository root, replacing the three identity values below.

```powershell
node store/package.cjs --name="PACKAGE_IDENTITY_NAME" --publisher="CN=PUBLISHER_IDENTITY" --display="PUBLISHER_DISPLAY_NAME" --arch=x64 --version=1.4.5.0
node store/package.cjs --name="PACKAGE_IDENTITY_NAME" --publisher="CN=PUBLISHER_IDENTITY" --display="PUBLISHER_DISPLAY_NAME" --arch=arm64 --version=1.4.5.0
```

Upload both generated MSIX files to the same Store submission. The Store signs accepted packages. Increase the version for each subsequent submission and keep the identity unchanged. The fourth version component must be zero.

For a local packaging check, use `node store/package.cjs --test --arch=x64`. Development packages use a placeholder identity and cannot be submitted to the Store. The script refuses to overwrite an existing package. Local installation requires appropriate signing and trust configuration.

The packaged build uses a Windows StartupTask for the optional startup setting. Startup is disabled by default and controlled by the user. The standalone build retains its existing startup behavior.
