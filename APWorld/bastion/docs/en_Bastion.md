# Bastion

## What is Bastion?

Bastion is the first game by Supergiant Games, released in 2011 to critical acclaim. It tells the story of a plucky boy and his hammer, trying to repair a broken world.

## What is Archipelago? 

Archipelago is a multi-game randomizer - imagine the key to a door in your world is behind a boss in your friend's world, who in turn will need their sword from your world, and so on. It allows players to combine their own games in exciting and unpredictable new ways.

## Okay, so how do they all fit together? What is this? 

This Bastion mod + APWorld allows Bastion to be played in the Archipelago environment, either as a standalone randomizer for one player, or as part of an Archipelago multiworld. For setup instructions, see [here](setup_en.md).

### How do items / locations / goals work in Bastion? How has the game been modified?  

Most of the game plays the same, other than that everything is randomly scattered amongst the multiworld. You start in the Bastion, and levels are playable in any order (once unlocked), and repeatable. 

The following in-game actions are Locations (sometimes more than one) - places you can find randomly placed Items (for either your game or someone else's). 

- Completing a Story Level. 
- All permanent pickups from levels - Weapons, Skills, Upgrade Components, and Mementos.
- Prizes from Proving Grounds.
- Purchases from the Lost-and-Found.
- Upgrading the Arsenal, Shrine, or Distillery. 
- Handing in the 7th Core.
- Talking to Rucks in the Bastion (to give you some starting Items).

The following things are Items - these are found in your or other worlds, and unlock things for Bastion. 

- Access to each Story Level or Proving Grounds. 
- All Buildings. 
- All Weapons and Secret Skills. 
- All Idols and Spirits. 
- All Mementos. 
- All Upgrade Components. 
- All Cores and Shards (7 of each). 
- Optionally, the ability to Roll. 
- Optionally, the Bullhead Shield. 
- Fragments can also be obtained as Items, as well as the usual ways. 

The following things are not (currently) randomised:

- Anything to do with the Dream levels, other than initially unlocking them based on Mementos. 
- Anything to do with Score Attack Mode, which is disabled.
- XP and Levelling Up. 
- Obtaining Fragments from enemies and levels.
- Enemies. 
- Weapon Upgrading.
- Shop Prices.

The game is completed when you make the endgame choice and proceed to the final credits. 
This requires 7 Cores, 7 Shards, and all 6 Buildings. 

## Supported versions

Currently, only the Steam version of the game is confirmed to work. 

## Under the hood

At a high level, the player runs BastionAP.exe, which loads your own copy of Bastion.exe. There are two threads we use - the game's own, and a separate new networking thread. 

The first thread is Bastion's own game thread, with the code modified by us, using the Harmony library. We modify, extend, or overwrite several pieces of vanilla game code or data, at runtime. No on-disk files for the vanilla game are modified. 

This thread handles things like locally reporting Archipelago Locations being completed, while blocking vanilla behaviour at those locations, or what the game should do when an Archipelago Item is received. 

The second thread is the network thread, built on top of the Archipelago.MultiClient.Net library. This handles actual network communication with an AP server. It hands off the communicated data, like 'hey you got a new Item', to the game thread. 

Some mod data is stored in Bastion's own save files. The expectation is that players will not attempt to use vanilla saves in a modded game or vice versa, and this is not supported. Back up your vanilla saves first if you care about them! 

## Problems? 

I'm sure there's issues hiding just out of sight, like Windbags lurking around the corner. Please reach out on our channel in the [Archipelago Discord](https://discord.com/channels/731205301247803413/1587954928931049513) if you have any issues or feedback! 

## Contributors

Bastion created by:

- Supergiant Games

AP Mod created and maintained by:

- fogmike
