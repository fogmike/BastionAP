# Bastion Setup Guide

### What is this? 

This page details the installation and play instructions. For a more general overview and details, please see [here](en_Bastion.md).

## Setup Overview

- Download and install the required mod, and add it to your local Bastion Steam install
- Set up an Archipelago room/server to connect to
- Start the game, connect to the running room, and have a good time!

## Required Software

- [Archipelago](https://github.com/ArchipelagoMW/Archipelago/releases/latest) - At least version 0.6.8.
- A Windows Steam copy of Bastion.
- The [latest released](https://github.com/fogmike/BastionAP/releases) copy of bastion.apworld.
- The [latest released](https://github.com/fogmike/BastionAP/releases) copy of BastionAP_Mod.zip.

## How to setup Bastion

- Find your local Bastion install folder - that's the one under something like ...Program Files (x86)/Steam/steamapps/common/Bastion. It should contain Bastion.exe.
- Extract the contents of BastionAP_Mod.zip into this directory. That should be a single BastionAP.exe program that lives in the same folder as your Bastion.exe, and a folder called BastionAP containing various DLLs, icons, or data files.
- To launch the modded version of Bastion, run BastionAP.exe. To launch an unmodded version of Bastion, just launch through Steam as usual.
- Some mod data is stored in Bastion's own save files. The expectation is that players will not attempt to use vanilla saves in a modded game or vice versa, and this is not supported. Back up your vanilla saves first if you care about them! 

## How to setup the initial Archipelago room

(These instructions assume a certain familiarity with Archipelago - please see www.archipelago.gg for more specific details, if required.)

Download and install Archipelago, if you haven't already got it. 

Download the .apworld file, and double-click it to install it into your local Archipelago. Open the Archipelago Launcher (or close and reload it, if it was already open).  

Use either Generate Template Options to create a stub YAML file you can edit directly, or use the Options Creator to flesh it out. Edit the YAML through either of these methods to get your desired game options.

Set up an Archipelago server using that YAML (and any others in the multiworld), as per normal Archipelago instructions, either locally or on the webhost. You're now ready to connect your game to this new server. 

## How to connect to a running game

Under the Main Menu or the Pause Menu there is a new screen called Archipelago Mod. Inside you will find the Connection settings. 

Configure these with your server's host, port, slot name, and (if applicable) password. You can Connect from this screen. You can also Disconnect from here if you wish.

You must connect to a server before starting a New Game. 

You can hit Continue Game freely before being Connected - it will attempt to reuse the credentials you have saved from previously. If the game you are trying to connect to is a different slot to what the saved game is expecting, it won't let you. If the connection is unavailable, you are able to play offline, and progress you make should be sent on the next connection. 

If you lose connection mid-game, a warning will appear in the HUD. You can continue to play and make progress, which will be sent on the next connection. You can retry the Connect from the Pause Menu manually - no automatic retries are made. 

## How to uninstall the Archipelago modifications to Bastion

You can play vanilla Bastion without uninstalling the mod - just launch through Steam as usual. The only catch is that loading a modded save may be in a weird state, and possibly softlocked. 

To uninstall the mod, find your local install directory of Bastion, and delete both BastionAP.exe and the BastionAP folder. Similar to above, an existing save may well be in an unusual state. 
